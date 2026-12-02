# Sprint 2: Pedidos, CQRS e inteligência de reposição

**Sprint Goal:** receber pedidos de venda e calcular quando e quanto comprar.

**Datas:** 01/12/2026 a 08/12/2026
**Milestone:** [Sprint 2](https://github.com/frankiwillian/stockflow/milestone/3)
**Quadro:** [StockFlow – Scrum](https://github.com/users/frankiwillian/projects/1)

## Histórias comprometidas

| Ordem | Issue | História | Pontos |
|---|---|---|---|
| 1 | [#25](https://github.com/frankiwillian/stockflow/issues/25) | [S2-01] CQRS na camada Application | 3 |
| 2 | [#26](https://github.com/frankiwillian/stockflow/issues/26) | [S2-02] Pedido de venda com reserva de estoque | 5 |
| 3 | [#27](https://github.com/frankiwillian/stockflow/issues/27) | [S2-03] Cálculos de reposição (estoque de segurança, ponto de pedido, EOQ) | 5 |
| 4 | [#28](https://github.com/frankiwillian/stockflow/issues/28) | [S2-04] Curva ABC com Dapper | 3 |
| 5 | [#29](https://github.com/frankiwillian/stockflow/issues/29) | [S2-05] Endpoint de situação de reposição | 2 |

**Total comprometido:** 18 story points. A Sprint 1 entregou 20, então o compromisso cabe na velocidade. Se a sprint apertar, a S2-05 é a primeira candidata a voltar para o backlog.

**Dependências:** a S2-01 vem primeiro, porque define o padrão das demais. A S2-02 marca as saídas por venda, que a S2-03 (demanda) e a S2-04 (consumo) usam. As fórmulas da S2-03 são domínio puro e podem começar em paralelo com a S2-02; só a leitura do histórico de vendas depende dela. A S2-05 depende da S2-02 e da S2-03.

## Checagem das regras

**100% gratuito:** nada pago entra na sprint.

| Item | Licença | Situação no ADR 0003 |
|---|---|---|
| Mediator / CQRS | Mediator próprio (sem pacote) ou alternativa MIT | Decidir no ADR da S2-01. MediatR 13+ continua descartado (gratuidade condicionada ao faturamento) |
| Dapper | Apache 2.0 | Já registrado |
| FluentValidation, Serilog | Apache 2.0 | Já registrados |

O backlog ainda citava "MediatR (licença Community)" na S2-01. A linha foi corrigida neste planning para ficar coerente com o ADR 0003.

**Feito para o avaliador:**
- **Ajuda:** `GET /replenishment` e `GET /reports/abc` mostram o valor do produto em duas chamadas, direto no Swagger.
- **Atrito:** os cálculos só dizem algo com histórico de vendas. Sem dados, o avaliador vê ES = 0 e a demanda manual. Fica para a S6-03 (dados de demonstração) compensar, com pelo menos 90 dias de vendas simuladas.
- **Cuidado:** o custo de pedido (S) e a taxa de manutenção (25%) da S2-03 precisam ter valores padrão. Nenhuma configuração nova pode ser obrigatória.

## Review

## Retrospectiva
