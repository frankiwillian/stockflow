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

**Entregue:** 5 de 5 histórias, 18 de 18 pontos. **Velocidade: 18.**

| Issue | História | PR | Pontos |
|---|---|---|---|
| [#25](https://github.com/frankiwillian/stockflow/issues/25) | [S2-01] CQRS na camada Application | [#31](https://github.com/frankiwillian/stockflow/pull/31) | 3 |
| [#26](https://github.com/frankiwillian/stockflow/issues/26) | [S2-02] Pedido de venda com reserva de estoque | [#32](https://github.com/frankiwillian/stockflow/pull/32) | 5 |
| [#27](https://github.com/frankiwillian/stockflow/issues/27) | [S2-03] Cálculos de reposição (estoque de segurança, ponto de pedido, EOQ) | [#33](https://github.com/frankiwillian/stockflow/pull/33) | 5 |
| [#28](https://github.com/frankiwillian/stockflow/issues/28) | [S2-04] Curva ABC com Dapper | [#34](https://github.com/frankiwillian/stockflow/pull/34) | 3 |
| [#29](https://github.com/frankiwillian/stockflow/issues/29) | [S2-05] Endpoint de situação de reposição | [#35](https://github.com/frankiwillian/stockflow/pull/35) | 2 |

**Pendências:** nenhuma.

### Métricas
- PRs com merge: 6 (os 5 da tabela e o [#30](https://github.com/frankiwillian/stockflow/pull/30), do planejamento).
- Testes: de 213 para 527, com 3.903 linhas novas em `tests/`. Todos passando no CI.
- Cobertura no [#35](https://github.com/frankiwillian/stockflow/pull/35), o último PR da sprint: 98,1% das linhas (1.414 de 1.441) e 93% dos branches (266 de 286).
- CI verde na `main`.

### Checagem das regras
**100% gratuito:** ok. Entraram dois pacotes, `Dapper` (Apache 2.0) e `Microsoft.Extensions.Logging.Abstractions` (MIT), com a licença conferida na versão usada. Os dois estão no [ADR 0003](../../adr/0003-dependencias-licencas-projeto-gratuito.md). O mediator é código do projeto ([ADR 0004](../../adr/0004-cqrs-com-mediator-proprio.md)). Nenhuma imagem Docker, serviço nem action nova.

**Feito para o avaliador:** com um problema. O teste foi feito em 02/12/2026, num clone limpo da `main` (`a4fc04e`), em Windows 11. Para não mexer no ambiente local, ele usou outras portas e passou senhas e connection strings por variáveis de ambiente, no lugar do `.env` e do `user-secrets`.
- **Problema:** com `localhost` na connection string do SQL Server, como está no README, a Api não sobe. O Redis também fica `Unhealthy` por `localhost`. Com `127.0.0.1`, os dois funcionam. Virou a issue [#36](https://github.com/frankiwillian/stockflow/issues/36). Só foi testado em uma máquina.
- **Tempo, com `127.0.0.1` no SQL Server:** 7 s até a infraestrutura ficar saudável, 20 s até a Api responder e 24 s até o fim do roteiro. As imagens Docker e os pacotes NuGet já estavam em cache, e a configuração manual não entra na conta.
- **Exemplos do README:** os dois deram o resultado descrito. O de reposição mostrou `Attention` e lote de 276. O de pedido mostrou saldo 10, 3 e 7 e a saída `Sale` no histórico.
- **Passos manuais novos:** nenhum. Os parâmetros de reposição têm valor padrão. Continuam o `.env` e as três connection strings, já cobertos pela S6-01.

## Retrospectiva

O Franklin respondeu de forma geral, para as Sprints 1 e 2 juntas, e não pergunta por pergunta: **"está tudo ótimo por enquanto, continue assim"**.

- **O que funcionou bem:** o processo como está.
- **O que precisa melhorar:** ele não apontou nada.
- **Ação para a próxima sprint:** manter o processo.

Fatos do histórico, que não são opinião dele:
- **Decisões do PO:** o endpoint para tentar de novo a reserva, o cliente do pedido em texto livre, os padrões de R$ 50,00 por pedido e 25% de manutenção, a regra do produto que cruza a linha na curva ABC, a regra de Ruptura e a ordem por urgência. Abrir a issue #36 agora, em vez de deixar para a Sprint 6, também foi decisão dele.
- **Planos:** os 5 foram aprovados sem ajustes.
- **Pendência de processo:** a Sprint 2 começou sem a review da Sprint 1, que foi feita junto com esta.
