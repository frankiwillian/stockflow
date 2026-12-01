# Sprint 0: Fundação

**Sprint Goal:** repositório profissional, solução .NET 10 estruturada, infraestrutura local e CI funcionando.

**Datas:** 01/12/2026 a 08/12/2026
**Milestone:** [Sprint 0](https://github.com/frankiwillian/stockflow/milestone/1)
**Quadro:** [StockFlow – Scrum](https://github.com/users/frankiwillian/projects/1)

## Histórias comprometidas

| Ordem | Issue | História | Pontos |
|---|---|---|---|
| 1 | [#1](https://github.com/frankiwillian/stockflow/issues/1) | [S0-01] Solução .NET 10 com Clean Architecture | 3 |
| 2 | [#2](https://github.com/frankiwillian/stockflow/issues/2) | [S0-02] Infraestrutura local com Docker Compose | 2 |
| 3 | [#3](https://github.com/frankiwillian/stockflow/issues/3) | [S0-03] Pipeline de CI no GitHub Actions | 3 |
| 4 | [#4](https://github.com/frankiwillian/stockflow/issues/4) | [S0-04] README inicial e primeiros ADRs | 2 |

**Total comprometido:** 10 story points

**Dependências:** S0-03 depende da S0-01 (precisa da solução e dos testes). S0-04 fica por último para o README refletir a estrutura e o badge de CI. S0-02 é independente.

## Review

**Entregue:** 4 de 4 histórias, 10 de 10 pontos. **Velocidade: 10.**

| Issue | História | PR | Pontos |
|---|---|---|---|
| [#1](https://github.com/frankiwillian/stockflow/issues/1) | [S0-01] Solução .NET 10 com Clean Architecture | [#6](https://github.com/frankiwillian/stockflow/pull/6) | 3 |
| [#2](https://github.com/frankiwillian/stockflow/issues/2) | [S0-02] Infraestrutura local com Docker Compose | [#7](https://github.com/frankiwillian/stockflow/pull/7) | 2 |
| [#3](https://github.com/frankiwillian/stockflow/issues/3) | [S0-03] Pipeline de CI no GitHub Actions | [#9](https://github.com/frankiwillian/stockflow/pull/9) | 3 |
| [#4](https://github.com/frankiwillian/stockflow/issues/4) | [S0-04] README inicial e primeiros ADRs | [#8](https://github.com/frankiwillian/stockflow/pull/8), [#10](https://github.com/frankiwillian/stockflow/pull/10) | 2 |

**Pendências:** nenhuma.

### Métricas
- PRs com merge: 6 (os 5 da tabela e o [#5](https://github.com/frankiwillian/stockflow/pull/5), do planejamento).
- Testes: 8 (regras de dependência entre camadas e smoke), com 120 linhas novas em `tests/`.
- Cobertura do último CI: 0% (0 de 7 linhas). Era o esperado, porque ainda não há código de domínio. As linhas medidas são o `Program.cs` da Api e do Worker.
- CI verde na `main`.

### Checagem das regras
**100% gratuito:** ok. Tudo o que entrou na sprint está no [ADR 0003](../../adr/0003-dependencias-licencas-projeto-gratuito.md): xUnit v3, Moq 4.21, Shouldly, NetArchTest, coverlet, as imagens SQL Server Developer, RabbitMQ 4 e Redis 8, e o GitHub Actions. Faltava o ReportGenerator (Apache 2.0, ferramenta local de cobertura), que foi registrado neste fechamento.

**Feito para o avaliador:** medido num clone limpo em 01/12/2026, o build levou 8 s e os testes 5 s (8 de 8 passando). A sprint adicionou dois passos manuais:
- copiar o `.env.example` para `.env` antes do `docker compose up`;
- `dotnet user-secrets` para as connection strings, por enquanto só documentado no README.

Os dois já estão cobertos pela S6-01 ("zero configuração: funciona logo após o `git clone`, sem criar `.env`"). Não foi preciso criar issue nova.

## Retrospectiva

O Franklin delegou o fechamento da sprint e pediu para seguir com o planejado, sem responder às perguntas da retrospectiva. Por isso esta seção não traz a opinião dele, só os fatos do histórico:
- **Decisões do PO:** as regras "100% gratuito" e "feito para o avaliador" ([#8](https://github.com/frankiwillian/stockflow/pull/8)), e manter a experiência do avaliador concentrada na Sprint 6.
- **Correções vindas de revisão:** a senha do SQL Server saiu dos argumentos do healthcheck. O CI passou a atualizar só os comentários de cobertura criados pelo bot. O Moq, que não era usado, saiu dos testes de integração.
- **Ação para a Sprint 1:** registrar as respostas da retrospectiva no fechamento da sprint, mesmo que curtas.
