# Sprint 1: Catálogo e estoque

**Sprint Goal:** cadastrar produtos e movimentar estoque com saldo sempre consistente, persistido em SQL Server.

**Datas:** 01/12/2026 a 08/12/2026
**Milestone:** [Sprint 1](https://github.com/frankiwillian/stockflow/milestone/2)
**Quadro:** [StockFlow – Scrum](https://github.com/users/frankiwillian/projects/1)

## Histórias comprometidas

| Ordem | Issue | História | Pontos |
|---|---|---|---|
| 1 | [#12](https://github.com/frankiwillian/stockflow/issues/12) | [S1-01] Entidade Produto e regras de domínio | 3 |
| 2 | [#13](https://github.com/frankiwillian/stockflow/issues/13) | [S1-02] Movimentação de estoque | 5 |
| 3 | [#14](https://github.com/frankiwillian/stockflow/issues/14) | [S1-03] Persistência com EF Core e SQL Server | 5 |
| 4 | [#15](https://github.com/frankiwillian/stockflow/issues/15) | [S1-04] API de produtos e estoque | 5 |
| 5 | [#16](https://github.com/frankiwillian/stockflow/issues/16) | [S1-05] Observabilidade básica | 2 |

**Total comprometido:** 20 story points. É o dobro da velocidade da Sprint 0 (10). Se a sprint apertar, a S1-05 é a primeira candidata a voltar para o backlog.

**Dependências:** a S1-02 depende da S1-01. A S1-03 depende das duas. A S1-04 e a S1-05 dependem da S1-03 e podem correr em qualquer ordem entre si.

## Checagem das regras

**100% gratuito:** tudo o que a sprint usa tem licença gratuita.

| Pacote | Licença | Situação no ADR 0003 |
|---|---|---|
| EF Core e o provider SqlServer | MIT | Já registrados |
| Testcontainers e Testcontainers.MsSql | MIT | Já registrados |
| FluentValidation | Apache 2.0 | Registrar na S1-04 |
| Interface do OpenAPI (Swashbuckle UI ou Scalar) | MIT | Escolher e registrar na S1-04 |
| Serilog | Apache 2.0 | Registrar na S1-05 |
| `AspNetCore.HealthChecks.*` | Apache 2.0 | Registrar na S1-05 |

Os testes com Testcontainers rodam no CI sem custo, porque os runners Ubuntu do GitHub Actions já têm Docker.

**Feito para o avaliador:**
- **Ajuda:** a migration aplicada automaticamente em Development, o Swagger com exemplos e o `/health` mostram rápido que o sistema está de pé.
- **Atrito:** a Api passa a exigir connection strings via `user-secrets`. Isso fica para a S6-01 compensar, junto com o `.env` ("zero configuração após o `git clone`").

## Review

**Entregue:** 5 de 5 histórias, 20 de 20 pontos. **Velocidade: 20.**

| Issue | História | PR | Pontos |
|---|---|---|---|
| [#12](https://github.com/frankiwillian/stockflow/issues/12) | [S1-01] Entidade Produto e regras de domínio | [#18](https://github.com/frankiwillian/stockflow/pull/18) | 3 |
| [#13](https://github.com/frankiwillian/stockflow/issues/13) | [S1-02] Movimentação de estoque | [#19](https://github.com/frankiwillian/stockflow/pull/19), [#20](https://github.com/frankiwillian/stockflow/pull/20) | 5 |
| [#14](https://github.com/frankiwillian/stockflow/issues/14) | [S1-03] Persistência com EF Core e SQL Server | [#21](https://github.com/frankiwillian/stockflow/pull/21) | 5 |
| [#15](https://github.com/frankiwillian/stockflow/issues/15) | [S1-04] API de produtos e estoque | [#22](https://github.com/frankiwillian/stockflow/pull/22) | 5 |
| [#16](https://github.com/frankiwillian/stockflow/issues/16) | [S1-05] Observabilidade básica | [#23](https://github.com/frankiwillian/stockflow/pull/23), [#24](https://github.com/frankiwillian/stockflow/pull/24) | 2 |

**Pendências:** nenhuma.

### Métricas
- PRs com merge: 8 (os 7 da tabela e o [#17](https://github.com/frankiwillian/stockflow/pull/17), do planejamento).
- Testes: de 8 para 213, com 2.156 linhas novas em `tests/`. Todos passando no CI.
- Cobertura no [#24](https://github.com/frankiwillian/stockflow/pull/24), o último PR da sprint: 97% das linhas (688 de 709) e 89,7% dos branches (140 de 156).
- Retrabalho: o #19 era empilhado e foi mergeado na branch do #18, então o #20 levou o mesmo código para a `main`. O #24 corrigiu o tempo limite dos health checks, porque o #23 entrou antes de a revisão automática terminar.

### Checagem das regras
Esta review foi feita em 02/12/2026, junto com a da Sprint 2.

**100% gratuito:** ok. Entraram 13 pacotes NuGet (EF Core, FluentValidation, Swagger UI, Serilog, health check do EF Core, `RabbitMQ.Client`, `StackExchange.Redis`, Testcontainers e `Microsoft.AspNetCore.Mvc.Testing`). A licença de cada um foi conferida na versão usada: MIT ou Apache 2.0, e Apache 2.0 ou MPL 2.0 no `RabbitMQ.Client`. Todos estão no [ADR 0003](../../adr/0003-dependencias-licencas-projeto-gratuito.md), assim como a ferramenta `dotnet-ef`. Nenhuma imagem Docker nem action nova.

**Feito para o avaliador:** com um problema.
- **Ajuda:** as migrations rodam sozinhas em Development, a raiz abre o Swagger e o `/health` mostra qual dependência falhou.
- **Configuração:** a connection string do SQL Server passou a ser obrigatória para a Api subir. A S6-01 já prevê resolver isso.
- **Problema:** as connection strings do README usam `localhost`, e com elas a Api não subiu na máquina testada (Windows 11). O texto é da Sprint 0, mas o erro só aparece desde que a Api se conecta ao banco. Virou a issue [#36](https://github.com/frankiwillian/stockflow/issues/36).
- **Tempo:** medido só na `main` do fim da Sprint 2. Veja a [review da Sprint 2](sprint-2.md).

## Retrospectiva

O Franklin respondeu de forma geral, para as Sprints 1 e 2 juntas, e não pergunta por pergunta: **"está tudo ótimo por enquanto, continue assim"**.

- **O que funcionou bem:** o processo como está.
- **O que precisa melhorar:** ele não apontou nada.
- **Ação para a próxima sprint:** manter o processo.

Fatos do histórico, que não são opinião dele:
- **Decisões do PO:** formato do SKU, exclusão só de produto sem movimentação, 422 para regra de negócio, Swagger UI e health checks próprios no lugar dos pacotes `AspNetCore.HealthChecks.*`.
- **Mudança no processo:** depois do #19, um PR que depende de outro sempre usa a `main` como base.
