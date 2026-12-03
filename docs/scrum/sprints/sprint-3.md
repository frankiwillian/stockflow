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

**Entregue:** 5 de 5 histórias, 19 de 19 pontos. **Velocidade: 19.**

| Issue | História | PR | Pontos |
|---|---|---|---|
| [#36](https://github.com/frankiwillian/stockflow/issues/36) | Connection strings do README falham com localhost no Windows | [#44](https://github.com/frankiwillian/stockflow/pull/44) | 1 |
| [#39](https://github.com/frankiwillian/stockflow/issues/39) | [S3-01] Infraestrutura de mensageria | [#45](https://github.com/frankiwillian/stockflow/pull/45) | 3 |
| [#40](https://github.com/frankiwillian/stockflow/issues/40) | [S3-02] Outbox transacional | [#46](https://github.com/frankiwillian/stockflow/pull/46) | 5 |
| [#41](https://github.com/frankiwillian/stockflow/issues/41) | [S3-03] Fluxo PedidoCriado → reserva de estoque | [#47](https://github.com/frankiwillian/stockflow/pull/47) | 5 |
| [#42](https://github.com/frankiwillian/stockflow/issues/42) | [S3-04] Alerta de estoque mínimo e sugestão de compra | [#48](https://github.com/frankiwillian/stockflow/pull/48) | 5 |

**Pendências:** nenhuma história. A S3-04 deixou um limite conhecido: quando o ponto de pedido sobe e passa do saldo, as vendas seguintes não geram sugestão de compra. Virou um critério da S4-04 ([#49](https://github.com/frankiwillian/stockflow/pull/49)), cuja estimativa precisa ser revista no planning da Sprint 4.

### Métricas
- PRs com merge: 7 (os 5 da tabela, o [#43](https://github.com/frankiwillian/stockflow/pull/43), do planejamento, e o [#49](https://github.com/frankiwillian/stockflow/pull/49), do backlog).
- Testes: de 527 para 676, com 2.504 linhas novas em `tests/`. Todos passando no CI.
- Cobertura no [#48](https://github.com/frankiwillian/stockflow/pull/48), o último PR com código: 98,1% das linhas (2.126 de 2.166) e 94,9% dos branches (395 de 416).
- CI verde na `main`.

### Checagem das regras
**100% gratuito:** ok. Nenhum pacote, imagem Docker, serviço nem action nova. O `RabbitMQ.Client` (Apache 2.0 ou MPL 2.0) e o `Testcontainers.RabbitMq` (MIT), com a licença conferida na versão usada, já estavam no [ADR 0003](../../adr/0003-dependencias-licencas-projeto-gratuito.md). Outbox, retry e idempotência são código do projeto.

**Feito para o avaliador:** ok, com duas observações. O teste foi feito em 02/12/2026, num clone limpo da `main` (`dcf9a6e`), em Windows 11. Para não mexer no ambiente local, ele usou outras portas e passou senhas e connection strings por variáveis de ambiente, no lugar do `.env` e do `user-secrets`.
- **Tempo:** 12 s até a infraestrutura ficar saudável, 35 s até a Api responder (o Worker subiu 12 s antes dela, de propósito) e 46 s até o fim dos dois exemplos. As imagens Docker e os pacotes NuGet já estavam em cache, e a configuração manual não entra na conta.
- **Exemplos do README:** os dois deram o resultado descrito. O da reserva passou por `Created`, `AwaitingStock`, `Reserved` (saldo 10, 3 e 7) e a saída `Sale`. O da sugestão de compra mostrou 276 unidades com o disponível em 90, cerca de 5 s depois do pedido.
- **`/health`:** SQL Server, RabbitMQ e Redis saudáveis com `127.0.0.1`. A falha da [#36](https://github.com/frankiwillian/stockflow/issues/36) não voltou.
- **Passos manuais novos:** rodar o Worker em outro terminal. A S6-01 já prevê subir tudo com um comando.
- **Observações no log do Worker, ainda sem decisão do PO:**
  - No console de Development, o correlation id das mensagens consumidas aparece como ``Dictionary`2[...]``, o que dificulta seguir um pedido da Api até o Worker.
  - Um conflito de concorrência esperado aparece com o stack trace inteiro. O Worker se recuperou sozinho em 5 s, mas quem avalia pode achar que algo quebrou.

## Retrospectiva

O Franklin respondeu de forma geral, e não pergunta por pergunta: **"continua tudo ok dentro do planejado, ótimo"**.

- **O que funcionou bem:** a sprint seguiu o planejado.
- **O que precisa melhorar:** ele não apontou nada.
- **Ação para a próxima sprint:** nenhuma nova.

Fatos do histórico, que não são opinião dele:
- **Decisões do PO:** a ordem de atendimento dos pedidos em espera (do mais antigo para o mais novo, pulando quem não cabe) e o que dispara a nova tentativa; quando a sugestão de compra nasce; aprovar só registrar a decisão; e fazer o merge da S3-04 com o limite do ponto de pedido que sobe, coberto depois pela S4-04.
- **Planos:** os das quatro histórias S3 foram aprovados sem ajustes.
- **Revisão automática:** na S3-04, achou o limite acima e uma falha, corrigida antes do merge: com o Worker parado, um produto já reabastecido recebia sugestão na volta.
- **Pendência de processo:** os ADRs 0001 a 0008 continuam como "Proposto".
