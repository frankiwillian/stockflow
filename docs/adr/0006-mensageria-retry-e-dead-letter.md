# 0006. Mensageria: topologia do RabbitMQ, retry e dead-letter

- **Status:** Proposto
- **Data:** 2026-12-02
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
Na Sprint 3, pedidos, estoque e compras passam a conversar por eventos. O ADR 0003 descartou o MassTransit, então a topologia, as novas tentativas e o tratamento de falhas ficam com o projeto, em cima do `RabbitMQ.Client`.

Três situações precisam de resposta:
- **Falha temporária** (banco fora, conflito de concorrência): tentar de novo mais tarde costuma resolver.
- **Falha permanente** (bug, mensagem ilegível): tentar para sempre só gasta recurso e esconde o problema.
- **Broker fora:** a Api e o Worker não podem depender da ordem em que as coisas sobem.

## Opções consideradas
1. **Esperar dentro do consumidor** (`Task.Delay` e nova tentativa em memória)
   - Prós: pouco código e nenhuma fila extra.
   - Contras: a mensagem com problema trava as que vêm atrás dela por minutos. Se o Worker reinicia, a contagem de tentativas se perde.
2. **Devolver para a fila na hora** (`nack` com requeue)
   - Prós: não precisa de nada além da fila.
   - Contras: não há espera entre as tentativas. Uma falha vira um laço que consome CPU e enche o log.
3. **Filas de espera com TTL**: a mensagem que falhou vai para uma fila sem consumidor e volta sozinha quando o tempo acaba
   - Prós: usa só recursos nativos do RabbitMQ. A espera sobrevive a reinícios, não trava ninguém e aparece no painel.
   - Contras: cria uma fila por intervalo e por consumidor, e a ordem entre mensagens se perde.
4. **Plugin de mensagens com atraso** (`rabbitmq_delayed_message_exchange`)
   - Prós: uma fila só, com qualquer intervalo.
   - Contras: precisa de uma imagem própria do RabbitMQ e depende de o provedor oferecer o plugin, o que complica o compose e o deploy gratuito.

## Decisão
Adotar a **opção 3**.

```mermaid
flowchart LR
    pub["Publisher"] -->|tipo do evento| ex{{"stockflow.events<br/>(topic)"}}
    ex --> q["fila do consumidor"]
    q --> c["Consumidor"]
    c -->|falhou| r["fila.retry.5s / 30s / 120s"]
    r -->|TTL| q
    c -->|acabaram as tentativas<br/>ou mensagem ilegível| d["fila.dead"]
```

- **Um exchange topic** (`stockflow.events`) recebe todos os eventos. A chave de roteamento é o tipo do evento, um nome estável como `sales-order.created`.
- **Uma fila durável por consumidor.** Dois consumidores do mesmo evento recebem uma cópia cada um, e um não atrasa o outro.
- **Três novas tentativas**, depois de 5 s, 30 s e 2 min. Depois disso, a mensagem vai para `<fila>.dead`. Uma mensagem que não pode ser lida vai direto.
- **A entrega é "pelo menos uma vez".** O publisher espera a confirmação do broker, e o consumidor só confirma a mensagem depois de tratá-la ou de copiá-la para outra fila. Uma queda no meio repete a mensagem, mas não a perde. Por isso os consumidores precisam ser idempotentes (S3-03).
- **A mensagem** é o evento em JSON, com id, tipo, data e correlation id também nas propriedades AMQP. Campos novos são ignorados por quem não os conhece. Campos obrigatórios ausentes tornam a mensagem ilegível.
- **A reconexão é do projeto**, e não a automática do cliente. Assim há um caminho só para "o broker ainda não subiu" e "a conexão caiu": declarar tudo e consumir de novo.
- **Publicar e consumir usam conexões separadas.** Com pouco disco ou memória, o broker bloqueia quem publica, e os consumidores precisam continuar esvaziando as filas.
- **Ao parar, o Worker termina a mensagem em andamento** (até 20 s) e a confirma. As que só estavam esperando voltam para a fila.
- **O tipo do erro vai no cabeçalho** da mensagem que falhou, sem o texto da exceção, que pode ter dados pessoais. O detalhe fica no log.

## Consequências
- Fica mais fácil: criar um consumidor novo (uma classe e uma linha de registro) e ver no painel do RabbitMQ o que está esperando e o que falhou de vez.
- Fica mais difícil: cada consumidor cria cinco filas. A ordem entre eventos não é garantida quando há retry, então nenhum consumidor pode depender dela.
- **Limite conhecido:** um evento publicado antes de a fila do consumidor existir não chega a ele. As filas são criadas quando o Worker conecta pela primeira vez e depois permanecem. O [ADR 0007](0007-outbox-transacional.md) resolve isso: quem publica cria as filas antes.
- **Sem reprocessamento automático:** tirar uma mensagem da `.dead` é manual, pelo painel. A contagem é zerada, então ela volta com todas as tentativas.
- **Plano gratuito da demo:** o CloudAMQP apaga filas paradas em 28 dias ([ADR 0003](0003-dependencias-licencas-projeto-gratuito.md)), e a `.dead` não tem consumidor. O que cair nela precisa ser olhado antes disso. O limite de 100 filas comporta cerca de 20 consumidores.
- Mudar os intervalos cria filas de espera novas, porque o TTL de uma fila não pode ser alterado. As antigas precisam ser apagadas à mão, depois de vazias.
- Revisitar se: a ordem dos eventos virar requisito, o volume pedir mais de um Worker com filas particionadas, ou a operação precisar reprocessar a `.dead` com frequência.
