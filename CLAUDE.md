# StockFlow

Sistema de gestão de estoque com reposição inteligente: ponto de pedido, estoque de segurança, lote econômico (EOQ) e curva ABC. Projeto de portfólio do Franklin Ribeiro, feito com Scrum e com o Claude Code como par de programação.

- Regras de negócio e fórmulas: `docs/produto/visao.md`
- Backlog e sprints: `docs/scrum/backlog.md`, `docs/scrum/sprints/`
- Decisões técnicas: `docs/adr/`
- Como a IA é usada no projeto: `docs/ai-workflow.md`

## Papéis
- **Franklin**: Product Owner, arquiteto e revisor. Aprova o plano de cada tarefa e faz o merge dos PRs.
- **Claude**: dev par. Planeja, implementa com testes, abre PR, revisa e corrige.

## Stack
- .NET 10 (LTS), ASP.NET Core Web API, C# com `Nullable` habilitado e warnings como erro
- EF Core + SQL Server (escrita), Dapper (relatórios e consultas pesadas)
- CQRS com mediator próprio (ADR 0004; MediatR descartado pelo ADR 0003), FluentValidation
- RabbitMQ (`RabbitMQ.Client`), Redis, Hangfire
- Angular (versão estável atual) em `web/`
- Testes: xUnit, Moq, Shouldly, Testcontainers, `WebApplicationFactory`
- Docker Compose, GitHub Actions, Render e MonsterASP.NET (demonstração pública, ADR 0016)

## Estrutura
```
src/StockFlow.Domain          entidades, value objects, regras e cálculos (sem dependência de infra)
src/StockFlow.Application     commands, queries, handlers, validações, interfaces
src/StockFlow.Infrastructure  EF Core, Dapper, RabbitMQ, Redis, outbox
src/StockFlow.Api             endpoints, auth JWT, DI, Swagger
src/StockFlow.Worker          consumidores de mensagens e jobs
tests/StockFlow.UnitTests
tests/StockFlow.IntegrationTests
web/                          front-end Angular
```

## Comandos
- Build: `dotnet build StockFlow.sln -warnaserror`
- Testes: `dotnet test --solution StockFlow.sln`
- Infra local: `docker compose up -d` (SQL Server, RabbitMQ, Redis)
- Migration: `dotnet ef migrations add <Nome> -p src/StockFlow.Infrastructure -s src/StockFlow.Api`
- Front: `cd web && npm ci && npm test -- --watch=false && npm run build`

## Regras de trabalho
- Uma história = uma issue = uma branch = um PR. Nunca commitar direto na `main`.
- Antes de escrever código, apresentar o plano e esperar a aprovação do Franklin.
- Regras de domínio e cálculos sempre com o teste escrito primeiro.
- Build e testes verdes antes de abrir PR.
- Commits em Conventional Commits, em inglês, com o número da issue: `feat(stock): add reorder point calculation (#12)`. Manter o trailer `Co-Authored-By` do Claude: ele é a evidência do trabalho com IA.
- Código, nomes e commits em inglês. Documentação, issues e PRs em português.
- Decisão técnica relevante vira ADR (skill `/adr`).
- Nunca fazer merge sem o Franklin pedir.
- Segredos só em `dotnet user-secrets` ou variáveis de ambiente. Nunca no repositório.
- Projeto 100% gratuito: toda ferramenta, biblioteca, serviço e alvo de deploy precisa ser gratuito (desenvolvimento, uso e deploy). Ao adicionar um pacote NuGet ou npm, conferir a licença e registrar no [ADR 0003](docs/adr/0003-dependencias-licencas-projeto-gratuito.md), que lista as escolhas, as alternativas descartadas (MediatR, MassTransit e FluentAssertions viraram comerciais) e os limites dos planos gratuitos. Dependência paga ou com gratuidade condicionada só entra com um novo ADR.

## Skills do projeto
`/sprint-planning N` · `/next-task [issue]` · `/daily` · `/sprint-review N` · `/adr <título>`
