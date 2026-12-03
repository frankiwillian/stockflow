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

**Entregue:** 4 de 4 histórias, 18 de 18 pontos. **Velocidade: 18.**

| Issue | História | PR | Pontos |
|---|---|---|---|
| [#51](https://github.com/frankiwillian/stockflow/issues/51) | [S4-01] Autenticação JWT e perfis | [#56](https://github.com/frankiwillian/stockflow/pull/56) | 5 |
| [#52](https://github.com/frankiwillian/stockflow/issues/52) | [S4-02] Multiempresa (multi-tenant) | [#57](https://github.com/frankiwillian/stockflow/pull/57) | 5 |
| [#54](https://github.com/frankiwillian/stockflow/issues/54) | [S4-04] Job noturno de recálculo | [#58](https://github.com/frankiwillian/stockflow/pull/58) | 5 |
| [#53](https://github.com/frankiwillian/stockflow/issues/53) | [S4-03] Cache com Redis | [#59](https://github.com/frankiwillian/stockflow/pull/59) | 3 |

**Pendências:** nenhuma história. A review achou uma falha na primeira subida da Api, que virou a [#60](https://github.com/frankiwillian/stockflow/issues/60).

### Métricas
- PRs com merge: 5 (os 4 da tabela e o [#55](https://github.com/frankiwillian/stockflow/pull/55), do planejamento).
- Testes: de 676 para 961, com 3.836 linhas novas em `tests/`. Todos passando no CI.
- Cobertura no [#59](https://github.com/frankiwillian/stockflow/pull/59), o último PR com código: 98,2% das linhas (3.118 de 3.175) e 94,5% dos branches (664 de 702).
- CI verde na `main`.

### Checagem das regras
**100% gratuito:** ok. Nenhuma imagem Docker, serviço nem action nova. Licenças conferidas nos próprios pacotes, na versão usada, e todas já estão no [ADR 0003](../../adr/0003-dependencias-licencas-projeto-gratuito.md). Nenhum pacote tem vulnerabilidade conhecida.

| Pacote novo | Licença |
|---|---|
| `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.Extensions.Identity.Core` e `Microsoft.IdentityModel.JsonWebTokens` | MIT |
| `Hangfire.Core`, `.NetCore`, `.AspNetCore` e `.SqlServer` | LGPL v3 |
| `Newtonsoft.Json` | MIT |

**Feito para o avaliador:** funciona, com uma falha na primeira subida. O teste foi feito em 03/12/2026, num clone limpo da `main` (`36b183a`), em Windows 11. Para não mexer no ambiente local, ele usou outras portas e passou senhas e connection strings por variáveis de ambiente, no lugar do `.env` e do `user-secrets`.
- **Falha:** com o Worker já rodando, como na ordem do README, a Api ficou 60 s parada ao criar o banco e caiu. Aconteceu em 1 de 7 criações do banco. Ao rodar de novo, ela sobe, mas o banco fica sem o `READ_COMMITTED_SNAPSHOT` ([#60](https://github.com/frankiwillian/stockflow/issues/60)).
- **Tempo:** 8 s até a infraestrutura ficar saudável e 36 s para os roteiros. Por causa da falha, não há um tempo contínuo do clone ao fim. As imagens Docker e os pacotes NuGet já estavam em cache.
- **Roteiros do README:** todos deram o resultado descrito, por `curl`, e não no navegador: reserva, sugestão de compra, perfis, empresas, job da noite e cache, incluindo parar o Redis.
- **Passos novos:** fazer login no Swagger e colar o token. Nenhuma configuração obrigatória nova em Development, e a connection string do Redis passou a ser opcional.
- **Continua da Sprint 3, sem decisão do PO:** no console do Worker em Development, o correlation id das mensagens aparece como ``Dictionary`2[...]``.

## Retrospectiva

O Franklin respondeu de forma geral, e não pergunta por pergunta: **"por enquanto tudo funcionando ok, o que não funciona já é reportado e sugerido solução, ótimo. Vamos seguir pra próxima sprint"**.

- **O que funcionou bem:** o que não funciona é reportado junto com uma solução sugerida.
- **O que precisa melhorar:** ele não apontou nada.
- **Ação para a próxima sprint:** nenhuma nova.

Fatos do histórico, que não são opinião dele:
- **Decisões do PO:** o que cada perfil pode fazer, login próprio, numeração dos pedidos por empresa, acesso próprio para o painel dos jobs, validade de 10 minutos do cache e `/health` com `Degraded` sem o Redis.
- **Planos:** os das quatro histórias foram aprovados sem ajustes.
- **Revisão automática:** na S4-04, achou que o job podia sugerir a compra de algo que acabara de chegar. Na S4-03, achou que uma alteração salva podia não descartar o cache. As duas foram corrigidas antes do merge.
- **Pendência de processo:** os ADRs 0001 a 0012 continuam como "Proposto". O Franklin revisou e aceitou todos em 03/12/2026, depois da review.
