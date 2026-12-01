# StockFlow

[![CI](https://github.com/frankiwillian/stockflow/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/frankiwillian/stockflow/actions/workflows/ci.yml)

Gestão de estoque com reposição inteligente: ponto de pedido, estoque de segurança, lote econômico (EOQ) e curva ABC.

> 🚧 Em desenvolvimento, com sprints semanais. Acompanhe o quadro Scrum na aba **Projects** e as decisões técnicas em [`docs/adr`](docs/adr).

**Stack:** .NET 10 · ASP.NET Core · EF Core · Dapper · SQL Server · CQRS · RabbitMQ · Redis · Hangfire · Angular · Docker · GitHub Actions · Azure

## Como rodar

### Pré-requisitos
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (com Docker Compose v2 ou mais recente)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Infraestrutura local
SQL Server, RabbitMQ e Redis sobem com o Docker Compose:

```powershell
Copy-Item .env.example .env   # depois troque as senhas no .env
docker compose up -d --wait   # espera os 3 serviços ficarem healthy
docker compose ps             # confere o status
```

| Serviço | Endereço (porta padrão) | Variável da porta | Credenciais (do `.env`) |
|---|---|---|---|
| SQL Server | `localhost,1433` | `MSSQL_PORT` | `sa` / `MSSQL_SA_PASSWORD` |
| RabbitMQ (AMQP) | `localhost:5672` | `RABBITMQ_PORT` | `RABBITMQ_USER` / `RABBITMQ_PASSWORD` |
| RabbitMQ (painel) | http://localhost:15672 | `RABBITMQ_MANAGEMENT_PORT` | `RABBITMQ_USER` / `RABBITMQ_PASSWORD` |
| Redis | `localhost:6379` | `REDIS_PORT` | `REDIS_PASSWORD` |

As portas ficam presas em `127.0.0.1` e podem ser trocadas no `.env`. Sem o `.env`, o compose para com um erro dizendo qual variável falta.

Nas senhas do `.env`, evite `$` (o Compose interpreta como variável; se precisar, escreva `$$`) e `;` (quebra a connection string do SQL Server).

Os containers usam `restart: unless-stopped`: voltam sozinhos quando o Docker Desktop inicia, até você rodar `docker compose stop`.

```powershell
docker compose stop          # para os serviços e mantém os dados
docker compose down          # remove os containers e mantém os volumes
docker compose down -v       # remove também os volumes (zera os bancos)
docker compose logs -f sqlserver
```

### Connection strings
Guarde as connection strings no `dotnet user-secrets`, nunca no `appsettings.json`. O exemplo abaixo é para a Api; o Worker (`src/StockFlow.Worker`) usa as mesmas chaves de RabbitMQ e Redis.

```powershell
dotnet user-secrets init -p src/StockFlow.Api   # só na primeira vez, se o projeto ainda não tiver UserSecretsId
dotnet user-secrets set "ConnectionStrings:SqlServer" "Server=localhost,1433;Database=StockFlow;User Id=sa;Password=<senha>;TrustServerCertificate=True" -p src/StockFlow.Api
dotnet user-secrets set "ConnectionStrings:RabbitMQ" "amqp://<usuario>:<senha>@localhost:5672/" -p src/StockFlow.Api
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379,password=<senha>" -p src/StockFlow.Api
```

### Build e testes
```powershell
dotnet build StockFlow.sln -warnaserror
dotnet test --solution StockFlow.sln
```

Cobertura de testes (o mesmo relatório que o CI publica em cada PR):
```powershell
dotnet tool restore
Remove-Item TestResults, coverage -Recurse -ErrorAction SilentlyContinue   # evita misturar execuções antigas
dotnet test --solution StockFlow.sln --results-directory TestResults --coverlet --coverlet-output-format cobertura
dotnet reportgenerator -reports:"TestResults/**/coverage.cobertura.*.xml" -targetdir:coverage -reporttypes:Html
start coverage/index.html
```

O CI (GitHub Actions) roda restore, build com `-warnaserror` e os testes com cobertura em cada PR e em cada push na `main`.

---

**Como o projeto é feito:** Scrum, com o Claude Code como par de programação. Veja [como a IA é usada](docs/ai-workflow.md).

Autor: [Franklin Ribeiro](https://www.linkedin.com/in/franklin-ribeiro-dev/)
