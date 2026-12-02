# Sprint 3: Mensageria e arquitetura orientada a eventos

**Sprint Goal:** pedidos, estoque e compras conversando por eventos no RabbitMQ, de forma confiável.

**Datas:** 02/12/2026 a 09/12/2026
**Milestone:** [Sprint 3](https://github.com/frankiwillian/stockflow/milestone/4)
**Quadro:** [StockFlow – Scrum](https://github.com/users/frankiwillian/projects/1)

## Histórias comprometidas

| Ordem | Issue | História | Pontos |
|---|---|---|---|
| 1 | [#36](https://github.com/frankiwillian/stockflow/issues/36) | Connection strings do README falham com localhost no Windows | 1 |
| 2 | [#39](https://github.com/frankiwillian/stockflow/issues/39) | [S3-01] Infraestrutura de mensageria | 3 |
| 3 | [#40](https://github.com/frankiwillian/stockflow/issues/40) | [S3-02] Outbox transacional | 5 |
| 4 | [#41](https://github.com/frankiwillian/stockflow/issues/41) | [S3-03] Fluxo PedidoCriado → reserva de estoque | 5 |
| 5 | [#42](https://github.com/frankiwillian/stockflow/issues/42) | [S3-04] Alerta de estoque mínimo e sugestão de compra | 5 |

**Total comprometido:** 19 story points. As Sprints 1 e 2 entregaram 20 e 18, então o compromisso cabe na velocidade. Se a sprint apertar, a S3-04 é a primeira candidata a voltar para o backlog, porque nenhuma outra história da sprint depende dela.

**Dependências:** a S3-02 depende da S3-01, e a S3-03 depende da S3-02. A S3-04 depende da S3-02 e da idempotência da S3-03. A #36 é independente e vem primeiro porque remove uma falha no primeiro contato com o projeto.

## Decisões do planning
- **A reserva passa para o Worker.** Hoje a criação do pedido já responde com o estoque reservado. Com a S3-03, o pedido nasce `Created` e o consumidor reserva logo depois.
- **A reserva automática na chegada do estoque entrou na S3-03**, que subiu de 3 para 5 pontos. A visão do produto deixava isso para a Sprint 3, mas nenhuma história cobria.

## Checagem das regras

**100% gratuito:** nada pago entra na sprint, e nenhum pacote novo está previsto.

| Item | Licença | Situação no ADR 0003 |
|---|---|---|
| `RabbitMQ.Client` | Apache 2.0 ou MPL 2.0 | Já registrado |
| `Testcontainers.RabbitMq` e `Testcontainers.MsSql` | MIT | Já registrados |
| Outbox e retry | Código do projeto | Já previsto (MassTransit descartado) |

**Feito para o avaliador:**
- **Ajuda:** a #36 corrige as connection strings do README. A S3-04 mostra o valor do produto de ponta a ponta: uma venda gera a sugestão de compra.
- **Atrito:** é preciso rodar o Worker junto com a Api e configurar nele as connection strings do SQL Server e do RabbitMQ. Sem o Worker, o pedido fica em `Created`. Fica para a S6-01 compensar, subindo tudo com um comando.
- **Cuidado:** o exemplo de reserva do README precisa mudar junto com a S3-03.

## Review

## Retrospectiva
