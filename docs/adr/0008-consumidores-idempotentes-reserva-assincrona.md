# 0008. Consumidores idempotentes e reserva de estoque assíncrona

- **Status:** Proposto
- **Data:** 2026-12-02
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
A reserva do pedido passa da Api para o Worker, por evento. O [ADR 0006](0006-mensageria-retry-e-dead-letter.md) e o [ADR 0007](0007-outbox-transacional.md) garantem que o evento chega **pelo menos uma vez**, então ele pode chegar repetido. A visão do produto exige que um evento processado duas vezes não mude o estoque duas vezes.

Com a reserva fora da criação do pedido, há duas perguntas novas: quem tenta de novo quando o estoque chega, e em que ordem os pedidos em espera são atendidos.

## Opções consideradas

### Como ignorar um evento repetido
1. **Tabela de mensagens processadas**, gravada na mesma transação do efeito
   - Prós: vale para qualquer consumidor, sem ele precisar pensar nisso.
   - Contras: uma consulta e uma linha a mais por evento, e uma tabela para limpar.
2. **Só regras do domínio** (reservar um pedido já reservado não faz nada)
   - Prós: nenhuma tabela.
   - Contras: cada consumidor precisa ser pensado para isso. Nem todo efeito tem um estado que denuncie a repetição.
3. **Marca no Redis**
   - Prós: rápida, com expiração automática.
   - Contras: fica fora da transação do banco. Uma queda entre as duas gravações perde ou repete o efeito.

### Ordem dos pedidos em espera
1. **Do mais antigo para o mais novo, pulando quem não cabe**
   - Prós: o estoque que chega é usado.
   - Contras: um pedido grande pode esperar muito, se pedidos menores continuarem levando o saldo.
2. **Fila rígida:** o primeiro que não cabe segura os outros
   - Prós: justa com pedidos grandes.
   - Contras: deixa estoque parado com pedidos que poderiam sair.

## Decisão
Adotar a **opção 1 em cada ponto**.

```mermaid
sequenceDiagram
    participant Api
    participant Banco
    participant Worker
    Api->>Banco: pedido (Created) + evento, num só commit
    Worker->>Banco: lê o outbox e publica no RabbitMQ
    Worker->>Banco: já processei este evento?
    Worker->>Banco: reserva + ProcessedMessages, num só commit
```

- **`ProcessedMessages`** guarda o consumidor (a fila) e o id do evento. A chave primária impede a segunda gravação, mesmo com dois Workers.
- **O consumidor só altera as entidades.** Quem grava é a infraestrutura, num `SaveChanges` único com a marca. É uma exceção ao commit explícito dos handlers ([ADR 0004](0004-cqrs-com-mediator-proprio.md)), porque é o que garante que efeito e marca fiquem juntos.
- **Se o consumidor falhar, a marca não fica**, e a nova tentativa funciona como a primeira.
- **As marcas ficam 30 dias** e depois são apagadas, pela mesma limpeza do outbox.
- **Dois eventos movem a reserva:**
  - `sales-order.created`, gravado na criação do pedido. O consumidor reserva ou deixa em espera.
  - `stock.became-available`, gravado quando o disponível de um produto aumenta: entrada, ajuste positivo ou cancelamento de um pedido reservado. O consumidor tenta reservar os pedidos pendentes desses produtos.
- **O segundo consumidor também olha os pedidos `Created`.** Assim, se o estoque chega enquanto um pedido novo está sendo avaliado, um dos dois o reserva. Se os dois mexerem no mesmo pedido, o controle de concorrência deixa um vencer, e o outro tenta de novo.
- **Um pedido cancelado ou já reservado à mão** quando o evento chega não é erro: o consumidor não faz nada.

## Consequências
- Fica mais fácil: criar um consumidor sem tratar repetição, e vender sem esperar a reserva. Ninguém precisa tentar de novo quando a mercadoria chega.
- Fica mais difícil: a resposta da criação não diz mais se há estoque. Quem integra precisa consultar o pedido depois. **Sem o Worker, o pedido fica em `Created`**, e só o endpoint `reserve` o reserva.
- **Efeitos fora do banco não estão protegidos.** Um consumidor que envie e-mail, por exemplo, pode enviar duas vezes se cair antes de gravar a marca.
- **Um pedido novo pode passar na frente de um mais antigo** que não cabe no saldo.
- **Tudo é gravado junto:** a chegada de um produto com muitos pedidos pendentes vira uma transação grande. Um conflito em um deles refaz todos, e depois de três novas tentativas a mensagem vai para a `.dead`. Nesse caso, os pedidos ficam em espera mesmo com saldo, até o próximo aumento de saldo, o `reserve` manual ou a devolução da mensagem à fila.
- **Pedidos anteriores a esta versão não têm evento.** Um que já esperava, com saldo disponível, só é reservado no próximo aumento de saldo ou pelo `reserve`.
- A reserva fica registrada com o usuário `system`.
- Revisitar se: pedidos grandes ficarem presos na espera, as transações de chegada de estoque ficarem lentas, ou surgir um consumidor com efeito fora do banco.
