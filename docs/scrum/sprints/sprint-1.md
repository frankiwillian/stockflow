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

## Retrospectiva
