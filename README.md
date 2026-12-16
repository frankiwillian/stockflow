# StockFlow

[![CI](https://github.com/frankiwillian/stockflow/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/frankiwillian/stockflow/actions/workflows/ci.yml)

Gestão de estoque com reposição inteligente: ponto de pedido, estoque de segurança, lote econômico (EOQ) e curva ABC.

**Veja funcionando, sem instalar nada:**

| | Endereço | Como usar |
|---|---|---|
| **Painel** | https://stockflow-panel.onrender.com | Clique em **gestor** e entre. A empresa já tem seis meses de vendas fictícias |
| **Api (Swagger)** | https://stockflow-demo-api.onrender.com | O Swagger abre na raiz. Entre pelo `POST /api/auth/login` e use o token em **Authorize** |

O primeiro acesso pode levar cerca de um minuto, porque a demonstração dorme depois de 15 minutos sem visitas. Mais detalhes em [Demonstração online](#demonstração-online).

> 🚧 Em desenvolvimento, com sprints semanais. Acompanhe o quadro Scrum na aba **Projects** e as decisões técnicas em [`docs/adr`](docs/adr).

## O problema
Pequenas e médias empresas costumam controlar estoque em planilha. O resultado é falta do item que mais vende, excesso do que quase não gira e compras feitas "no olho". O StockFlow calcula **quando** comprar (ponto de pedido com estoque de segurança) e **quanto** comprar (lote econômico), classifica os itens pela curva ABC e avisa automaticamente quando é hora de repor.

Regras de negócio e fórmulas: [`docs/produto/visao.md`](docs/produto/visao.md).

## Stack
| Camada | Tecnologia | Para quê |
|---|---|---|
| Plataforma | .NET 10 (LTS), C# com `Nullable` e warnings como erro | [ADR 0002](docs/adr/0002-dotnet-10-lts.md) |
| API | ASP.NET Core Web API, JWT, OpenAPI | Endpoints e autenticação |
| Aplicação | CQRS, FluentValidation | Commands, queries e validações |
| Dados | EF Core + SQL Server (escrita), Dapper (relatórios) | Persistência e consultas pesadas |
| Mensageria | RabbitMQ (`RabbitMQ.Client`) com outbox | Eventos de estoque e alertas de reposição |
| Cache e jobs | Redis, Hangfire | Cache de consultas e conferência noturna da reposição e da curva ABC |
| Front-end | Angular, Angular Material | Painel web |
| Testes | xUnit, Moq, Shouldly, Testcontainers, NetArchTest, Vitest | Unitários, integração, regras de arquitetura e front-end |
| Entrega | Docker Compose, GitHub Actions, Render e MonsterASP.NET (planos gratuitos, sem cartão) | Ambiente local, CI e deploy |

Todo o projeto usa só ferramentas e serviços gratuitos. As licenças e os limites estão no [ADR 0003](docs/adr/0003-dependencias-licencas-projeto-gratuito.md).

## Arquitetura
Clean Architecture com DDD ([ADR 0001](docs/adr/0001-clean-architecture-ddd.md)): as dependências apontam para o domínio, e testes de arquitetura (NetArchTest) fazem o CI falhar se alguma camada violar essa regra.

```mermaid
flowchart LR
    web["Angular<br/>(web/)"] -->|HTTP + JWT| api

    subgraph entrada["Pontos de entrada"]
        api["StockFlow.Api"]
        worker["StockFlow.Worker"]
    end

    subgraph nucleo["Núcleo"]
        app["StockFlow.Application<br/>commands, queries, validações"]
        domain["StockFlow.Domain<br/>entidades e cálculos"]
    end

    infra["StockFlow.Infrastructure<br/>EF Core, Dapper, RabbitMQ, Redis, outbox"]

    api --> app
    worker --> app
    api -. DI .-> infra
    worker -. DI .-> infra
    app --> domain
    infra --> app

    infra --> sql[("SQL Server")]
    infra --> mq[["RabbitMQ"]]
    infra --> redis[("Redis")]
    mq -->|eventos| worker
```

| Projeto | Responsabilidade |
|---|---|
| `src/StockFlow.Domain` | Entidades, value objects e cálculos (estoque de segurança, ponto de pedido, EOQ, ABC), sem dependência de infraestrutura |
| `src/StockFlow.Application` | Casos de uso (commands e queries), validações e as interfaces de que precisa |
| `src/StockFlow.Infrastructure` | Implementações: EF Core, Dapper, RabbitMQ, Redis e outbox |
| `src/StockFlow.Api` | Endpoints HTTP, autenticação JWT, OpenAPI e composição (DI) |
| `src/StockFlow.Worker` | Publicação do outbox, consumidores de mensagens e jobs agendados |
| `tests/` | Testes unitários (incluindo os de arquitetura) e de integração |
| `web/` | Front-end Angular |

## Status
| Sprint | Objetivo | Situação |
|---|---|---|
| 0 | Fundação: solução .NET 10, Docker Compose, CI, README e ADRs | ✅ Concluído (10/10 pontos) |
| 1 | Catálogo de produtos e movimentação de estoque | ✅ Concluído (20/20 pontos) |
| 2 | Pedidos de venda, CQRS, cálculos de reposição e curva ABC | ✅ Concluído (18/18 pontos) |
| 3 | Mensageria: outbox, reserva por eventos e sugestão de compra | ✅ Concluído (19/19 pontos) |
| 4 | Login e perfis, multiempresa, job noturno e cache | ✅ Concluído (18/18 pontos) |
| 5 | Painel Angular para os três perfis | ✅ Concluído (20/20 pontos) |
| 6 | Deploy e acabamento | 🚧 [Em andamento](docs/scrum/sprints/sprint-6.md) |

## Demonstração online
**Painel:** https://stockflow-panel.onrender.com · **Api e Swagger:** https://stockflow-demo-api.onrender.com

Clique em **gestor** e entre: a empresa já tem seis meses de vendas fictícias. Sem visitas, a Api dorme depois de 15 minutos, e o primeiro acesso depois disso leva cerca de um minuto. O painel avisa enquanto ela acorda. Tudo roda em planos gratuitos, sem cartão em nenhum serviço ([ADR 0016](docs/adr/0016-demonstracao-publica-no-render-e-na-monsterasp.md)), e cada merge na `main` publica uma nova versão ([docs/deploy.md](docs/deploy.md)).

## Rodando em 5 minutos
Só é preciso o [Docker](https://www.docker.com/products/docker-desktop/) (ou Podman, ou Rancher Desktop):

```powershell
git clone https://github.com/frankiwillian/stockflow.git
cd stockflow
docker compose up -d --wait
```

Abra http://localhost:8080, clique em **gestor** e entre. A empresa já tem seis meses de vendas fictícias (veja [Dados de demonstração](#dados-de-demonstração)).

- **Tempo:** cerca de 1 min 30 s do clone ao painel com dados, tanto no CI, sem nenhum cache, quanto numa máquina com as imagens base já baixadas. Na primeira vez, some o download de cerca de 2,5 GB de imagens (o SQL Server sozinho tem 1,5 GB), que depende da conexão: a 100 Mbit/s, são uns 3 a 4 minutos, e o total fica perto do limite de 5.
- **O que sobe:** SQL Server, RabbitMQ, Redis, a Api, o Worker e o painel, sem `.env` e sem instalar o .NET nem o Node.js.
- **Swagger e jobs:** a Api fica em http://localhost:8081, com o Swagger na raiz e o painel dos jobs em `/jobs`.
- **Senhas:** as do compose são públicas de propósito, como a dos usuários de teste, e todas as portas ficam presas em `127.0.0.1` ([ADR 0014](docs/adr/0014-sistema-inteiro-com-um-comando.md)). Não abra essas portas para a rede.
- **Para parar:** `docker compose stop`. Para apagar tudo, inclusive os dados: `docker compose down -v`.
- **Uma versão nova** do código pede `docker compose up -d --wait --build`.
- **Banco separado:** os dados fictícios ficam no banco `StockFlowDemo`, e o `dotnet run` usa o `StockFlow`. Os dois moram no mesmo volume.

Se algo não subir:
- **Porta ocupada:** é comum já haver um SQL Server na 1433 ou outro serviço na 8080. Troque a porta só para este comando, por exemplo `$env:MSSQL_PORT=14330; $env:WEB_PORT=8090; docker compose up -d --wait` no PowerShell. As variáveis estão na tabela de [Infraestrutura local](#infraestrutura-local).
- **Memória:** o SQL Server precisa de uns 2 GB livres no Docker.
- **Mac com chip Apple ou Linux ARM:** não existe imagem ARM do SQL Server, então ele roda emulado, mais devagar. No Linux ARM, a emulação precisa do `qemu` (`binfmt`) instalado.
- **Senhas trocadas ou `.env` apagado:** o volume guarda a senha de quando foi criado, e aí o SQL Server não passa no healthcheck. Rode `docker compose down -v` e suba de novo.

## Como rodar no desenvolvimento
Para mudar o código, a Api, o Worker e o painel rodam fora do Docker, e só a infraestrutura fica nele.

### Pré-requisitos
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (com Docker Compose v2 ou mais recente). Se a licença do Docker Desktop não cobrir o seu caso, use Podman ou Rancher Desktop ([ADR 0003](docs/adr/0003-dependencias-licencas-projeto-gratuito.md))
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js](https://nodejs.org/) 24 LTS (24.15 ou mais recente), só para o painel web

### Infraestrutura local
SQL Server, RabbitMQ e Redis sobem com o Docker Compose. Diga o nome dos três, ou o compose sobe também a Api, o Worker e o painel:

```powershell
docker compose up -d --wait sqlserver rabbitmq redis   # espera os 3 serviços ficarem healthy
docker compose ps                                      # confere o status
```

| Serviço | Endereço (porta padrão) | Variável da porta | Credenciais |
|---|---|---|---|
| SQL Server | `127.0.0.1,1433` | `MSSQL_PORT` | `sa` / `MSSQL_SA_PASSWORD` |
| RabbitMQ (AMQP) | `127.0.0.1:5672` | `RABBITMQ_PORT` | `RABBITMQ_USER` / `RABBITMQ_PASSWORD` |
| RabbitMQ (painel) | http://127.0.0.1:15672 | `RABBITMQ_MANAGEMENT_PORT` | `RABBITMQ_USER` / `RABBITMQ_PASSWORD` |
| Redis | `127.0.0.1:6379` | `REDIS_PORT` | `REDIS_PASSWORD` |

As portas ficam presas em `127.0.0.1` e podem ser trocadas no `.env`. Use `127.0.0.1` nas conexões, e não `localhost`: no Windows, `localhost` pode resolver primeiro para IPv6 (`::1`), onde nada escuta, e a conexão falha por tempo esgotado. Sem o `.env`, valem as senhas públicas do compose (`stockflow` e `StockFlow-local-2026`). Para usar as suas, copie o `.env.example` para `.env` e troque as senhas: ele tem prioridade.

Nas senhas do `.env`, evite `$` (o Compose interpreta como variável; se precisar, escreva `$$`) e `;` (quebra a connection string do SQL Server). O compose também põe as senhas nas connection strings da Api e do Worker do jeito que estão, então evite ainda `@ : / # %` (quebram a do RabbitMQ) e `,` (quebra a do Redis). Ao trocar ou apagar o `.env`, rode `docker compose down -v`: o volume guarda a senha antiga.

Os containers usam `restart: unless-stopped`: voltam sozinhos quando o Docker Desktop inicia, até você rodar `docker compose stop`.

```powershell
docker compose stop          # para os serviços e mantém os dados
docker compose down          # remove os containers e mantém os volumes
docker compose down -v       # remove também os volumes (zera os bancos)
docker compose logs -f sqlserver
```

### Connection strings
Guarde as connection strings no `dotnet user-secrets`, nunca no `appsettings.json`. A Api e o Worker compartilham o mesmo `user-secrets`, então basta rodar os comandos uma vez.

```powershell
dotnet user-secrets set "ConnectionStrings:SqlServer" "Server=127.0.0.1,1433;Database=StockFlow;User Id=sa;Password=<senha>;TrustServerCertificate=True" -p src/StockFlow.Api
dotnet user-secrets set "ConnectionStrings:RabbitMQ" "amqp://<usuario>:<senha>@127.0.0.1:5672/" -p src/StockFlow.Api
dotnet user-secrets set "ConnectionStrings:Redis" "127.0.0.1:6379,password=<senha>" -p src/StockFlow.Api
```

Sem a `ConnectionStrings:SqlServer`, a Api não sobe e diz o que falta. A do Redis é opcional: sem ela, tudo funciona, e as consultas vão sempre ao banco. Se você já tinha configurado com `localhost`, rode os comandos de novo com `127.0.0.1`.

### Parâmetros de reposição (opcional)
O lote econômico usa dois valores que valem para todos os produtos. Nada precisa ser configurado: sem eles, vale o padrão.

| Chave | Padrão | Significado |
|---|---|---|
| `Replenishment:OrderCost` | `50` | Custo de fazer um pedido de compra (R$) |
| `Replenishment:AnnualHoldingRate` | `0.25` | Custo de manter o estoque por um ano, como fração do custo unitário (0.25 = 25%) |

Para trocar, use o `appsettings.json` ou variáveis de ambiente (`Replenishment__OrderCost=80`), sempre com ponto decimal. **Use os mesmos valores na Api e no Worker:** a Api calcula a situação de reposição, e o Worker, as sugestões de compra. Um valor inválido impede os dois de subir, com uma mensagem que diz qual chave conferir.

### Banco de dados
Em Development, a Api cria o banco e aplica as migrations do EF Core sozinha ao subir (`dotnet run --project src/StockFlow.Api`). Para criar uma migration nova:

```powershell
dotnet tool restore
dotnet ef migrations add <Nome> -p src/StockFlow.Infrastructure -s src/StockFlow.Api -o Persistence/Migrations
```

O teste `Migrations_ShouldMatchModel` falha se o modelo mudar sem uma migration nova.

Se o seu banco é de antes de existirem empresas, a migration `AddCompanies` põe tudo o que já havia na "Empresa 1", a mesma do `gestor`. Uma mensagem publicada pela versão antiga não diz a empresa e iria para a `<fila>.dead`. Por isso, atualize nesta ordem:

1. Pare a Api antiga.
2. Espere uns 3 minutos com o Worker antigo ligado, até as filas (menos as `.dead`) ficarem vazias no painel do RabbitMQ.
3. Pare o Worker antigo e suba a Api e o Worker novos.

### Dados de demonstração
Num banco novo, o `dotnet run` da Api enche a Empresa 1 com uma distribuidora de ferragens fictícia: 50 produtos e seis meses de pedidos, compras e ajustes, até ontem. A carga leva uns 5 s e acontece uma vez só. Os números são sempre os mesmos, e as datas contam a partir do dia da carga.

Entre como `gestor` e veja:

| Tela | O que há nela |
|---|---|
| Painel do gestor | 7 produtos em ruptura e 5 em atenção. Na curva ABC, 13 produtos A, 17 B e 20 C |
| Sugestões de compra | 7 em aberto, 164 aprovadas e 1 rejeitada |
| Pedidos de venda | 724 pedidos: 694 expedidos, 24 cancelados, 4 reservados e 2 aguardando estoque |

Para ver o estoque chegar a quem espera, com o Worker rodando: o pedido mais novo aguarda a trena `MAN-007`, que está em falta porque o fornecedor atrasou. Registre uma entrada de 100 no produto, e o pedido passa a **Reservado** em poucos segundos.

- **A Empresa 2 fica vazia:** entre como `gestor2` para ver que uma empresa não enxerga a outra.
- **Um banco com produtos não muda:** se a Empresa 1 já tem algum, a carga não faz nada.
- **Para recomeçar:** pare a Api e o Worker e rode `docker compose down -v`, que **apaga todos os dados locais**. Depois suba tudo de novo. Vale fazer isso se os dados ficarem velhos, porque a demanda só conta os últimos 90 dias.
- **Para começar vazio:** num banco novo, rode `dotnet run --project src/StockFlow.Api -- --DemoData:Enabled=false`. A opção vale só para aquela execução: use-a até cadastrar o primeiro produto.

A opção `DemoData:Enabled` vem ligada no `launchSettings.json`. Fora de Development, a Api não sobe com ela.

### Worker
O Worker publica os eventos gravados pela Api e consome os que chegam pelo RabbitMQ. Rode em outro terminal:

```powershell
dotnet run --project src/StockFlow.Worker
```

É ele que reserva o estoque dos pedidos, na criação e quando chega mercadoria, e que cria as sugestões de compra. **Sem o Worker, o pedido fica em `Created` e não há sugestões.** A ordem de subida não importa, porque, com o RabbitMQ ou o banco fora, ou antes de a Api criar as tabelas, o Worker espera e tenta de novo a cada 5 s. Sem a `ConnectionStrings:RabbitMQ` ou a `ConnectionStrings:SqlServer`, ele não sobe e diz o que falta.

Os eventos são salvos na tabela `OutboxMessages`, na mesma transação da mudança que os causou, e publicados em até 2 s. Se o RabbitMQ estiver fora, eles esperam na tabela ([ADR 0007](docs/adr/0007-outbox-transacional.md)).

Uma mensagem que falha é tentada de novo depois de 5 s, 30 s e 2 min. Se continuar falhando, vai para a fila `<fila>.dead`, visível no painel do RabbitMQ ([ADR 0006](docs/adr/0006-mensageria-retry-e-dead-letter.md)).

#### Jobs
Todo dia, às 2h de Brasília, o Worker recalcula os números de todos os produtos, empresa por empresa, e cria as sugestões de compra que nenhuma movimentação acusou ([ADR 0011](docs/adr/0011-recalculo-noturno-com-hangfire.md)). Se ele estava parado nessa hora, o job roda quando ele voltar.

O painel do Hangfire fica na Api, em http://localhost:5130/jobs. Em Development, entre com o usuário `operacao` e a senha `StockFlow-demo-2026`. Esse acesso é só do painel, e os usuários das empresas não entram nele.

### API
Com a infraestrutura no ar e a connection string configurada:

```powershell
dotnet run --project src/StockFlow.Api
```

Abra http://localhost:5130. A raiz leva ao **Swagger UI**, com exemplos em cada campo. O documento OpenAPI fica em `/openapi/v1.json`. A interface só é publicada em Development.

Antes de chamar os outros endpoints, entre com um usuário de teste, como explica a seção [Login e perfis](#login-e-perfis).

| Método e rota | O que faz |
|---|---|
| `POST /api/auth/login`, `/refresh` e `/logout` | Entra com usuário e senha, renova os tokens e encerra a sessão |
| `POST /api/products` | Cadastra o produto (e o saldo zerado) |
| `GET /api/products?search=&page=&pageSize=` | Lista paginada. A busca aceita parte do nome ou o SKU exato |
| `GET`, `PUT` e `DELETE /api/products/{id}` | Detalhe, alteração (o SKU não muda) e exclusão (só sem movimentação, sem pedido de venda e sem compra aprovada) |
| `POST /api/products/{id}/stock/movements` | Entrada (`Inbound`), saída (`Outbound`, só do disponível) ou ajuste (`Adjustment`, com motivo) |
| `GET /api/products/{id}/stock` | Saldo físico, reservado e disponível |
| `GET /api/products/{id}/stock/movements` | Histórico paginado, do mais recente para o mais antigo |
| `POST /api/sales-orders` | Cria o pedido de venda (`Created`). O Worker reserva em seguida: tudo ou nada (`Reserved` ou `AwaitingStock`) |
| `GET /api/sales-orders?status=&page=&pageSize=` | Pedidos, do mais novo para o mais antigo. `status`: `Created`, `AwaitingStock`, `Reserved`, `Shipped` ou `Cancelled` |
| `GET /api/sales-orders/{id}` | Detalhe do pedido, com o status e os itens |
| `POST /api/sales-orders/{id}/ship` | Expede: baixa o físico e a reserva, com uma saída `Sale` por item (documento `SO-000123`) |
| `POST /api/sales-orders/{id}/cancel` | Cancela um pedido não expedido e devolve a reserva |
| `POST /api/sales-orders/{id}/reserve` | Tenta reservar na hora, sem esperar o Worker |
| `GET /api/reports/abc?page=&pageSize=` | Curva ABC dos últimos 12 meses: totais por classe e produtos do maior para o menor valor de consumo |
| `GET /api/reports/stock` | Valor do estoque agora e quantos produtos estão em ruptura e em atenção |
| `GET /api/replenishment?page=&pageSize=` | Situação de reposição: saldo disponível, ES, PP, EOQ e status (`Stockout`, `Attention`, `Ok`), do mais urgente para o menos. Traz também a classe ABC da última noite |
| `GET /api/purchase-suggestions?status=&page=&pageSize=` | Sugestões de compra, da mais nova para a mais antiga. `status`: `Open`, `Approved` ou `Rejected` |
| `POST /api/purchase-suggestions/{id}/approve` e `/reject` | Aprova ou rejeita a sugestão. A decisão é final e não mexe no estoque |

Para ver a reserva funcionando no Swagger, com a Api **e o Worker** rodando e o login do `gestor`:

1. Cadastre um produto e crie um pedido de 3 unidades. A resposta mostra `Created`.
2. Consulte o pedido cerca de 2 s depois: ele está em `AwaitingStock`, porque não há saldo.
3. Registre uma entrada de 10 e consulte de novo: o pedido passou a `Reserved` sozinho, e o saldo é físico 10, reservado 3, disponível 7.
4. Expeça o pedido e veja a saída `Sale` no histórico.

Para ver a sugestão de compra, sem esperar 30 dias de vendas e também com o Worker rodando:

1. Cadastre um produto com o SKU `AAA-001`, para ele aparecer primeiro nas listas, `manualDailyDemand` 10, `leadTimeDays` 9, `unitCost` 20 e `packMultiple` 12. O ponto de pedido dele é 90.
2. Registre uma entrada de 100. Em `GET /api/replenishment`, o status é `Ok`.
3. Crie um pedido de 10 unidades. A reserva leva o saldo disponível a 90, e o status passa a `Attention`.
4. Cerca de 5 s depois, consulte `GET /api/purchase-suggestions`: há uma sugestão `Open` de 276 unidades.
5. Aprove a sugestão. Quando a mercadoria chegar, registre a entrada de 276.

Para ver o job da noite sem esperar a noite, com a Api e o Worker rodando:

1. Cadastre um produto igual ao do exemplo acima, com outro SKU, e não registre nenhuma entrada. Ele nunca movimentou, então não há sugestão.
2. Abra http://localhost:5130/jobs/recurring e entre com `operacao` e a senha `StockFlow-demo-2026`.
3. Marque `nightly-recalculation` e clique em **Trigger now**.
4. Cerca de 10 s depois, consulte `GET /api/purchase-suggestions`: a sugestão de 276 unidades está lá. Em `GET /api/replenishment`, o produto ganhou a `abcClass` e a data dela.
5. Rode o job de novo: a data muda, e a sugestão não se repete.

A lista de produtos e a curva ABC ficam guardadas no Redis por até 10 minutos e são descartadas quando algo muda ([ADR 0012](docs/adr/0012-cache-de-consultas-com-redis.md)). O header `X-Cache` da resposta diz de onde ela veio. Para ver o cache funcionando, com o login do `gestor` e pelo menos um produto cadastrado:

1. Chame `GET /api/products` duas vezes. A primeira resposta traz `x-cache: MISS` (veio do banco), e a segunda, `x-cache: HIT` (veio do Redis). Se a primeira já for `HIT`, alguém fez a mesma consulta há menos de 10 minutos.
2. Altere o nome de um produto com `PUT /api/products/{id}`.
3. Chame `GET /api/products` de novo: é `MISS`, já com o nome novo.
4. Pare o Redis com `docker compose stop redis` e repita a consulta: ela continua respondendo, sempre com `MISS`. Para voltar, use `docker compose start redis`, espere uns 10 s e consulte duas vezes: a segunda é `HIT` de novo.

Os erros seguem o `ProblemDetails` (RFC 9457) e trazem um `code` estável:

| Status | Quando |
|---|---|
| 400 | Campos inválidos (`request.validation`, com os erros por campo em `errors`) ou requisição malformada (`request.invalid`) |
| 401 | Sem login ou com o token vencido (`auth.unauthenticated`), usuário ou senha errados (`auth.invalid_credentials`) ou refresh token que não vale mais (`auth.invalid_refresh_token`) |
| 403 | O perfil não pode fazer isso (`auth.forbidden`) |
| 404 | Produto, pedido ou sugestão de compra não encontrado, ou de outra empresa |
| 409 | SKU duplicado, produto com movimentação, pedido ou compra aprovada, ou atualização concorrente |
| 422 | Regra de negócio, por exemplo `stock.insufficient_stock` ou `sales_order.invalid_status` |
| 429 | Mais de 10 tentativas de login, ou 10 senhas erradas no painel dos jobs, em um minuto (`auth.too_many_attempts`) |

### Login e perfis
Todo endpoint exige login, menos o `/health/live`, o `/health/ready`, o login e o refresh. Em Development, a Api cria os usuários de teste, e nada precisa ser configurado:

| Usuário | Empresa | Perfil | O que pode fazer |
|---|---|---|---|
| `operador` | Empresa 1 | Operador (`Operator`) | Movimentar o estoque e cuidar dos pedidos de venda |
| `comprador` | Empresa 1 | Comprador (`Buyer`) | Cadastrar produtos, ver a reposição e decidir as sugestões de compra |
| `gestor` | Empresa 1 | Gestor (`Manager`) | Tudo, incluindo a curva ABC |
| `gestor2` | Empresa 2 | Gestor (`Manager`) | Tudo, mas só na empresa 2 |

A senha dos quatro é `StockFlow-demo-2026`. Ela é pública de propósito, e a Api só cria esses usuários em Development. Nunca leve um banco de Development para produção.

Para entrar pelo Swagger:

1. Abra `POST /api/auth/login`, clique em **Try it out** e em **Execute**. O exemplo já vem com o `gestor`.
2. Copie o `accessToken` da resposta, sem as aspas.
3. Clique em **Authorize**, no topo da página, cole o token e confirme.

O token vale 15 minutos. Depois disso, a Api responde 401: entre de novo ou use o `refreshToken` em `POST /api/auth/refresh`. Para ver os perfis funcionando, entre como `operador` e chame `GET /api/reports/abc`: a resposta é 403. A tabela completa está na [visão do produto](docs/produto/visao.md#perfis-de-acesso), e as escolhas técnicas, no [ADR 0009](docs/adr/0009-login-proprio-com-jwt.md).

#### Várias empresas
Cada usuário pertence a uma empresa e só vê os dados dela. A empresa sai do token, e nenhum endpoint a recebe como parâmetro. Para ver o isolamento no Swagger:

1. Com o `gestor`, cadastre um produto e copie o `id` da resposta.
2. Faça login com o `gestor2` e troque o token no **Authorize** (**Logout** e depois cole o novo).
3. Chame `GET /api/products/{id}` com o `id` copiado: a resposta é 404, como se o produto não existisse. Ele também não aparece em `GET /api/products`.
4. Cadastre um produto com o mesmo SKU: funciona, porque o SKU é único por empresa. O primeiro pedido da empresa 2 é o `SO-000001`.

O Worker atende todas as empresas, e cada evento leva a sua. As escolhas estão no [ADR 0010](docs/adr/0010-multiempresa-por-coluna.md).

#### Fora de Development
Configure por variáveis de ambiente, com `__` no lugar de `:` (por exemplo, `Jwt__Key` e `FirstManager__Company`):

| Chave | Obrigatória | Para quê |
|---|---|---|
| `Jwt:Key` | Sim | Assina os tokens. Pelo menos 32 bytes aleatórios. Sem ela, a Api não sobe |
| `FirstManager:Company`, `FirstManager:UserName` e `FirstManager:Password` | Só na primeira vez, as três juntas | Criam a empresa e o primeiro gestor dela, se o banco não tiver nenhum usuário. Se ele já tinha produtos de antes de existirem empresas, use `Empresa 1` como nome, porque os dados estão nela. A senha tem de 12 a 128 caracteres. Aplique as migrations antes (`dotnet ef database update -p src/StockFlow.Infrastructure -s src/StockFlow.Api --connection "<connection string>"`), porque só em Development a Api faz isso sozinha. Remova as três chaves depois: com elas, a Api não sobe se o banco estiver fora |
| `Cors:AllowedOrigins` (`Cors__AllowedOrigins__0`, `__1`...) | Não | Os domínios de um painel que chama a Api de outro domínio, como na demonstração pública. Sem ela, nenhum outro site chama a Api |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | Só atrás de um proxy | Com `true`, o limite de tentativas de login conta cada visitante pelo último endereço do `X-Forwarded-For`, e não pelo endereço do proxy. Sem proxy na frente, deixe desligada, porque qualquer um poderia mandar o header |
| `ForwardedHeaders:ForwardedForHeaderName` | Não | Outro header de onde ler o visitante, para um proxy que não o põe no fim do `X-Forwarded-For`. No Render, que passa pela Cloudflare, é `True-Client-IP` |
| `JobsDashboard:UserName` e `JobsDashboard:Password` | Não, mas as duas juntas | Abrem o painel dos jobs em `/jobs`. A senha tem pelo menos 12 caracteres. Sem elas, o painel não existe. Use só por HTTPS, porque o navegador envia a senha em toda requisição |

O ambiente `Demo` é a demonstração pública ([ADR 0016](docs/adr/0016-demonstracao-publica-no-render-e-na-monsterasp.md) e [docs/deploy.md](docs/deploy.md)). Ele roda as migrations, cria os usuários de teste e carrega os dados de demonstração na partida, como Development, e mostra o Swagger. No resto, ele se comporta como produção: a `Jwt:Key` é obrigatória, o log sai em JSON e o `/health/ready` mostra só o `status`.

Em Development, a `Jwt:Key` é opcional: sem ela, a Api gera uma chave a cada execução, e o token antigo deixa de valer quando ela reinicia. Para manter a mesma chave:

```powershell
dotnet user-secrets set "Jwt:Key" "$(New-Guid)$(New-Guid)" -p src/StockFlow.Api
```

### Painel web
Com a Api rodando, em outro terminal:

```powershell
cd web
npm ci      # só na primeira vez e quando as dependências mudarem
npm start
```

Se o PowerShell disser que a execução de scripts foi desabilitada, use `npm.cmd` no lugar de `npm`. O painel espera a Api em http://localhost:5130, o endereço do `dotnet run`. No Visual Studio, escolha o perfil `http`.

Há três builds:
- **`npm run build`:** o de produção, sem os usuários de teste. Ele falha se a senha deles aparecer.
- **`demo`:** usado só pela imagem do `docker compose`, com os usuários de teste.
- **`online`:** a demonstração pública. Ele chama a Api em outro domínio e avisa quando ela está acordando. O Render grava o endereço da Api com `node scripts/point-to-api.mjs <url>`.

Abra http://localhost:4200 e clique em um dos usuários de teste para preencher o login. O menu muda com o perfil: o `operador` não vê a reposição, as sugestões de compra nem o painel do gestor.

Para ver uma venda gerar a sugestão de compra, com a Api **e o Worker** rodando, entre como `gestor`:

1. Em **Produtos e estoque**, clique em **Novo produto**. Use um SKU como `AAA-002`, para ele aparecer primeiro nas listas, e preencha nome, custo `20`, prazo `9`, embalagem `12` e demanda por dia `10`.
2. Abra **Reposição**: o produto está em **Ruptura**, com ponto de pedido 90 e lote de compra 276.
3. Clique no nome dele e registre uma entrada de 100. Em **Reposição**, ele passou a **OK**.
4. Em **Pedidos de venda**, clique em **Novo pedido**. Preencha o cliente, escolha o produto e informe a quantidade 10. Depois de **Criar pedido**, a página passa de **Criado** a **Reservado** sozinha, em poucos segundos.
5. Em **Reposição**, com 90 disponíveis, o produto passou a **Atenção**. Em **Sugestões de compra**, há uma compra de 276 para decidir. Se ela ainda não estiver lá, espere uns 5 s e abra a tela de novo.
6. Aprove a compra. O estoque não muda: a entrada é registrada quando a mercadoria chega.
7. Volte ao pedido e clique em **Expedir**. No histórico do produto, aparece a venda com o número do pedido.
8. Abra **Painel do gestor**. Há um produto a mais em atenção, e o valor em estoque inclui as 90 unidades a R$ 20 (R$ 1.800,00). O gráfico da curva ABC mostra só os 20 produtos de maior valor, então este não aparece nele.

O painel guarda a sessão, renova o token sozinho e sai de todas as abas de uma vez. As escolhas estão no [ADR 0013](docs/adr/0013-sessao-no-front-end.md).

### Saúde e logs
- **`GET /health/live`** responde 200 sem checar nada: diz só que o processo está de pé. Uma dependência fora não faz a plataforma reiniciar a Api.
- **`GET /health/ready`** confere o SQL Server, o RabbitMQ e o Redis, com uma entrada por dependência. O resultado vale por 5 s, para que várias sondas não abram uma conexão cada uma. Fora de Development (em produção ou em homologação), a resposta traz só o `status`, e o detalhe fica no log. `Health:ShowDetails=true` liga o detalhe num ambiente que não é Development. Responde 200 (`Healthy`) com tudo no ar e 503 (`Unhealthy`) sem o SQL Server ou o RabbitMQ. Se só o Redis faltar, responde 200 com `Degraded`, porque a Api continua funcionando sem o cache. É o jeito mais rápido de saber se o `docker compose` subiu e se as connection strings estão certas:

```json
{
  "status": "Healthy",
  "totalDurationMs": 42,
  "checks": {
    "sqlserver": { "status": "Healthy", "durationMs": 12, "description": null },
    "rabbitmq": { "status": "Healthy", "durationMs": 35, "description": null },
    "redis": { "status": "Healthy", "durationMs": 8, "description": "PING 1 ms" }
  }
}
```

- **Logs estruturados (Serilog):** texto legível no console em Development e JSON compacto nos outros ambientes. Cada requisição gera uma linha com método, rota, status e tempo, e outra com o caso de uso executado (`Handled CreateProductCommand in 12.3 ms`). Essa segunda linha traz só o nome do caso de uso, nunca os dados enviados.
- **Correlation id:** envie `X-Correlation-Id` (até 64 caracteres: letras, dígitos, `-`, `_` e `.`) ou deixe a Api gerar um. O id volta no header da resposta, aparece em todos os logs da requisição e vem no campo `correlationId` dos erros. Assim dá para achar no log o que aconteceu com uma resposta específica. O `traceId` que também aparece nos erros é outra coisa: é o id técnico do rastreamento do ASP.NET Core, enquanto o `correlationId` é o que o cliente envia e acompanha.

### Build e testes
```powershell
dotnet build StockFlow.sln -warnaserror
dotnet test --solution StockFlow.sln
```

Os do painel web, dentro de `web/`:

```powershell
npm run lint
npm test -- --watch=false
npm run build
```

Os testes de integração sobem um SQL Server descartável com o Testcontainers, então o **Docker precisa estar rodando**. O compose não é necessário para os testes. Na primeira execução, a imagem do SQL Server é baixada (cerca de 1,5 GB).

Cobertura de testes (o mesmo relatório que o CI publica em cada PR):
```powershell
dotnet tool restore
Remove-Item TestResults, coverage -Recurse -ErrorAction SilentlyContinue   # evita misturar execuções antigas
dotnet test --solution StockFlow.sln --results-directory TestResults --coverlet --coverlet-output-format cobertura --coverlet-include "[StockFlow.*]*" --coverlet-exclude-by-file "**/Persistence/Migrations/*.cs"
dotnet reportgenerator -reports:"TestResults/**/coverage.cobertura.*.xml" -targetdir:coverage -reporttypes:Html
start coverage/index.html
```

O CI (GitHub Actions) roda restore, build com `-warnaserror` e os testes com cobertura em cada PR e em cada push na `main`. Outro job confere o lint, os testes e o build do painel web.

---

**Como o projeto é feito:** Scrum, com o Claude Code como par de programação. Veja [como a IA é usada](docs/ai-workflow.md).

Autor: [Franklin Ribeiro](https://www.linkedin.com/in/franklin-ribeiro-dev/)
