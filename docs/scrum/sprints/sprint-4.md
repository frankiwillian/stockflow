# Sprint 4: Segurança, multiempresa, cache e jobs

**Sprint Goal:** sistema pronto para vários clientes, com acesso controlado e recálculo automático.

**Datas:** 02/12/2026 a 09/12/2026
**Milestone:** [Sprint 4](https://github.com/frankiwillian/stockflow/milestone/5)
**Quadro:** [StockFlow – Scrum](https://github.com/users/frankiwillian/projects/1)

## Histórias comprometidas

| Ordem | Issue | História | Pontos |
|---|---|---|---|
| 1 | [#51](https://github.com/frankiwillian/stockflow/issues/51) | [S4-01] Autenticação JWT e perfis | 5 |
| 2 | [#52](https://github.com/frankiwillian/stockflow/issues/52) | [S4-02] Multiempresa (multi-tenant) | 5 |
| 3 | [#54](https://github.com/frankiwillian/stockflow/issues/54) | [S4-04] Job noturno de recálculo | 5 |
| 4 | [#53](https://github.com/frankiwillian/stockflow/issues/53) | [S4-03] Cache com Redis | 3 |

**Total comprometido:** 18 story points. As Sprints 1, 2 e 3 entregaram 20, 18 e 19, então o compromisso cabe na velocidade. Se a sprint apertar, a S4-03 é a primeira candidata a voltar para o backlog, porque nenhuma outra história da sprint depende dela e o Sprint Goal não cita o cache.

**Dependências:** a S4-02 depende da S4-01, porque a empresa sai do token. A S4-04 depende das duas: o dashboard usa os perfis, e o job roda empresa por empresa. A S4-03 depende da S4-02, porque a chave do cache tem a empresa. A S4-04 vem antes da S4-03 porque faz parte do Sprint Goal.

## Decisões do planning
- **A S4-04 subiu de 3 para 5 pontos.** No fim da Sprint 3, ela ganhou o critério de criar sugestões de compra para os produtos que nenhuma movimentação acusou ([#49](https://github.com/frankiwillian/stockflow/pull/49)).

## Checagem das regras

**100% gratuito:** nada pago entra na sprint. Licenças conferidas em 02/12/2026.

| Item | Licença | Situação no ADR 0003 |
|---|---|---|
| `Microsoft.AspNetCore.Authentication.JwtBearer` | MIT | Registrar na S4-01 |
| `Microsoft.Extensions.Identity.Core` (hash de senha) | MIT | Registrar na S4-01, se for usado |
| Hangfire (Core, AspNetCore e SqlServer) | LGPL v3 | Já registrado. Hangfire Pro e Ace são pagos e ficam fora |
| `StackExchange.Redis` | MIT | Já registrado |
| `Microsoft.Extensions.Caching.Hybrid` ou `.StackExchangeRedis` | MIT | Registrar na S4-03, se for usado |

Limite a lembrar no deploy: o Upstash Free tem 500 mil comandos de Redis por mês.

**Feito para o avaliador:**
- **Ajuda:** os perfis e as duas empresas de teste mostram controle de acesso e isolamento de dados direto no Swagger.
- **Atrito:** o Swagger passa a exigir login, e todos os exemplos do README mudam. A S4-01 compensa com usuários de teste em Development, botão "Authorize" e passo a passo.
- **Cuidado:** o segredo do JWT não pode virar configuração obrigatória em Development. O job noturno precisa poder ser rodado na hora, pelo dashboard.

## Review

## Retrospectiva
