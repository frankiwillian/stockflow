# 0007. Outbox transacional e publicação pelo Worker

- **Status:** Proposto
- **Data:** 2026-12-02
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
Um caso de uso que muda o estoque ou um pedido precisa também avisar o resto do sistema. Banco e RabbitMQ não dividem uma transação, então fazer as duas coisas em sequência abre uma brecha: uma queda entre elas perde o evento (salvou e não publicou) ou anuncia algo que não aconteceu (publicou e não salvou).

Duas decisões anteriores ficaram em aberto para esta história:
- O [ADR 0004](0004-cqrs-com-mediator-proprio.md) previa rever o commit explícito nos handlers.
- O [ADR 0006](0006-mensageria-retry-e-dead-letter.md) registrou que um evento publicado antes de a fila do consumidor existir não chega a ele.

## Opções consideradas

### Como não perder o evento
1. **Outbox**: o evento vai para uma tabela na mesma transação, e outro processo o publica depois
   - Prós: ou ficam os dois, ou nenhum. O RabbitMQ pode estar fora no momento do commit.
   - Contras: o evento sai com um pequeno atraso, pode sair repetido, e a tabela precisa ser consultada e limpa.
2. **Publicar depois do commit**
   - Prós: quase nenhum código.
   - Contras: é a brecha descrita acima.
3. **Change Data Capture do SQL Server**
   - Prós: não precisa consultar a tabela de tempos em tempos.
   - Contras: pede um conector a mais para operar, e o evento passa a ser o formato da tabela, não um contrato.

### Quem cria o evento
1. **O handler, de forma explícita** (`outbox.Add(evento)` antes do `SaveChangesAsync`)
   - Prós: quem lê o caso de uso vê o que ele publica. O domínio não sabe que existe mensageria.
   - Contras: um handler novo pode esquecer o evento. Os testes de cada história cobrem isso.
2. **Eventos de domínio**, recolhidos das entidades dentro do `SaveChanges`
   - Prós: a entidade sempre avisa, qualquer que seja o handler.
   - Contras: mais código e um passo escondido para traduzir o evento de domínio no evento público.

### Quem publica
1. **O Worker**
   - Prós: ele conhece os consumidores, então cria as filas antes de publicar. A Api não precisa do RabbitMQ.
   - Contras: com o Worker parado, os eventos esperam.
2. **A Api**
   - Prós: funciona sem o Worker.
   - Contras: pode publicar antes de as filas existirem, e o RabbitMQ descartaria o evento.

## Decisão
Adotar a **opção 1 em cada ponto**.

```mermaid
flowchart LR
    h["Handler"] -->|um SaveChanges| db[("Agregado +<br/>OutboxMessages")]
    db -->|pendentes, a cada 2 s| w["Worker"]
    w -->|publica e espera a confirmação| ex{{"stockflow.events"}}
    w -->|marca PublishedAt| db
```

- **`IEventOutbox` é a única forma de publicar** a partir da Application. O commit continua explícito no handler, como no ADR 0004.
- **O Worker lê os pendentes a cada 2 s**, em lotes de 20, do mais antigo para o mais novo. Só marca um evento depois da confirmação do RabbitMQ.
- **Uma falha interrompe o lote**, e o Worker tenta de novo em 5 s, sem limite de tentativas. O que já foi confirmado fica marcado.
- **As filas são criadas antes de publicar**, a cada conexão nova de publicação. Isso resolve o limite do ADR 0006 para os consumidores registrados no Worker.
- **Um evento com consumidor registrado precisa chegar a pelo menos uma fila.** O RabbitMQ também confirma o que descarta, então, sem nenhuma fila, a publicação falha e o evento continua pendente.
- **Vários Workers podem rodar juntos:** cada um bloqueia as linhas do seu lote, e os outros pulam essas linhas.
- **Formato:** a tabela guarda o JSON exatamente como ele vai para o RabbitMQ, com id, tipo, data e correlation id em colunas. Os eventos devem levar ids e quantidades, não dados pessoais.
- **O correlation id da requisição acompanha o evento** até o log do consumidor e até os eventos que o consumidor gravar.
- **Os publicados ficam 7 dias na tabela**, para conferência, e depois são apagados. Os pendentes nunca são apagados.

## Consequências
- Fica mais fácil: publicar um evento sem pensar em falha do RabbitMQ, e ver no banco o que saiu, quando e por causa de qual requisição.
- Fica mais difícil: nada reage na hora. Entre o commit e o consumidor passam até 2 s, mais a fila.
- **A entrega é "pelo menos uma vez".** Uma queda entre publicar e marcar repete o evento. Os consumidores precisam ser idempotentes (S3-03).
- **A ordem não é garantida** com retry no consumidor, com mais de um Worker ou com commits simultâneos.
- **Um evento que o RabbitMQ sempre recuse trava os que vêm depois dele.** Só um bug produz isso, como um nome de tipo acima de 255 bytes. O aviso se repete no log a cada 5 s, e a correção é manual.
- **Apagar à mão a fila de um consumidor pode perder eventos dele.** O RabbitMQ só avisa quando nenhuma fila recebe o evento. Se outro consumidor do mesmo evento ainda tem a sua, a falta passa despercebida até o Worker recriar a fila, cerca de 5 s depois.
- **Um consumidor novo não recebe o passado:** só os eventos publicados depois que a fila dele existe.
- **Demo gratuita:** a consulta a cada 2 s deve impedir a pausa automática do Azure SQL e gastar em poucos dias a cota mensal ([ADR 0003](0003-dependencias-licencas-projeto-gratuito.md)). Não afeta o uso local. A história de deploy (S6-02) precisa resolver isso, por exemplo ligando o Worker só sob demanda.
- Revisitar se: o atraso de 2 s incomodar, o volume pedir mais que lotes de 20 em sequência, ou vários handlers precisarem publicar o mesmo evento (aí os eventos de domínio passam a valer a pena).
