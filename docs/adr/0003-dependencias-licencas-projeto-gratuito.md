# 0003. Dependências, licenças e a regra "projeto 100% gratuito"

- **Status:** Aceito
- **Data:** 2026-12-01
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
Três bibliotecas muito comuns em projetos .NET mudaram para licença comercial a partir de 2025:

- **MediatR** (13+) e AutoMapper, da Lucky Penny Software: a licença Community é grátis para quem fatura menos de US$ 5 milhões por ano, para uso educacional e para ambientes que não são de produção. Acima disso, é preciso uma licença paga. As versões antigas continuam sob a licença da época (Apache 2.0 no MediatR, MIT no AutoMapper) ([anúncio](https://www.jimmybogard.com/automapper-and-mediatr-commercial-editions-launch-today/)).
- **MassTransit** (v9+), da Massient: é um produto comercial e precisa de licença paga. A v8 continua open source (Apache 2.0), mas a manutenção oficial vai só até o fim de 2026 ([anúncio da v9](https://masstransit.io/introduction/v9-announcement)).
- **FluentAssertions** (8+), da Xceed: o uso comercial exige licença paga (US$ 129,95 por desenvolvedor por ano). A v7 continua Apache 2.0 ([InfoQ](https://www.infoq.com/news/2025/01/fluent-assertions-v8-license)).

Além disso, o **Redis 8** passou a ser distribuído sob RSALv2, SSPLv1 ou AGPLv3, à escolha de quem usa, e só a AGPLv3 é aprovada pela OSI. O **Valkey**, fork da Linux Foundation feito a partir do Redis 7.2.4, continua BSD-3 ([licenças do Redis](https://redis.io/legal/licenses/)).

O StockFlow é um projeto de portfólio que precisa ser clonado, rodado e publicado por qualquer pessoa sem custo, inclusive por um recrutador que queira testá-lo. Em 2026-12-01 o Product Owner decidiu que **o projeto inteiro deve usar só opções gratuitas**.

## Opções consideradas
1. **Usar as bibliotecas comerciais dentro da licença Community/não comercial**
   - Prós: são as bibliotecas mais conhecidas e as mais citadas nas vagas.
   - Contras: a gratuidade depende de condições (faturamento, uso não comercial) que mudam e precisam ser reavaliadas. Quem fizer fork para uso comercial herda o problema, e as versões novas podem endurecer os termos.
2. **Fixar as últimas versões open source (MediatR 12, MassTransit 8, FluentAssertions 7)**
   - Prós: são grátis e conhecidas.
   - Contras: ficam congeladas, sem correções de segurança no longo prazo. A manutenção oficial do MassTransit 8 termina no fim de 2026, e um projeto novo em .NET 10 já nasceria preso a versões que não evoluem.
3. **Regra "100% gratuito", com alternativas permissivas e mantidas**
   - Prós: não há custo nem risco jurídico para quem clonar o projeto. A decisão fica explícita e auditável, e o projeto mostra que sabe avaliar licenças e implementar padrões sem depender de framework.
   - Contras: há mais código próprio (mensageria com `RabbitMQ.Client` e outbox) e os planos gratuitos de nuvem têm limites que restringem a demo publicada.

## Decisão
Adotar a **regra "projeto 100% gratuito"**: toda ferramenta, biblioteca, serviço e alvo de deploy precisa ser gratuito para desenvolver, usar e publicar. Ao adicionar um pacote NuGet ou npm, a licença é conferida e registrada na tabela abaixo. Uma dependência paga ou com gratuidade condicionada só entra com um novo ADR.

### Bibliotecas e ferramentas
| Necessidade | Escolha | Licença | Descartado (motivo) |
|---|---|---|---|
| Mediator / CQRS | Mediator próprio ([ADR 0004](0004-cqrs-com-mediator-proprio.md)) | — (código do projeto) | MediatR 13+ (gratuidade condicionada); `Mediator` do martinothamar (MIT, ficou como alternativa no ADR 0004) |
| Logging na Application | `Microsoft.Extensions.Logging.Abstractions` (só as interfaces, para o `LoggingBehavior`) | MIT | — |
| Mensageria | `RabbitMQ.Client` com outbox próprio | Apache 2.0 / MPL 2.0 | MassTransit 9+ (comercial); MassTransit 8 (fim da manutenção oficial em 2026) |
| Asserções nos testes | Shouldly | BSD-3 | FluentAssertions 8+ (comercial) |
| Mocks | Moq | BSD-3 | — (a 4.20.0 trazia o SponsorLink, que foi removido na 4.20.2; o projeto usa a 4.21) |
| Testes | xUnit v3, Testcontainers (com os módulos `Testcontainers.MsSql`, `Testcontainers.RabbitMq` e `Testcontainers.Redis`), NetArchTest, coverlet, `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory`) | Apache 2.0 / MIT | — (o `.nuspec` do NetArchTest.Rules 1.3.2 não declara licença; o repositório é MIT. O pacote está sem release desde 2021, e o fork `NetArchTest.eNhancedEdition` é a alternativa se ele parar de funcionar) |
| Jobs agendados | Hangfire, só os pacotes open source: `Hangfire.Core`, `Hangfire.NetCore`, `Hangfire.AspNetCore` (painel) e `Hangfire.SqlServer` ([ADR 0011](0011-recalculo-noturno-com-hangfire.md)). O Hangfire depende do `Newtonsoft.Json`, e o projeto fixa a versão 13.0.4 porque a mínima pedida (11.0.1) tem uma vulnerabilidade conhecida | LGPL v3 / MIT (`Newtonsoft.Json`) | Hangfire Pro e Ace (proprietários); Quartz.NET (Apache 2.0, também gratuito, mas sem painel) |
| Cache | Redis 8 em dev (imagem `redis:8-alpine`), com o cliente `StackExchange.Redis` (MIT) ([ADR 0012](0012-cache-de-consultas-com-redis.md)) | AGPLv3 (uma das três opções) | — |
| Cache (alternativa) | Valkey, compatível com o mesmo cliente | BSD-3 | Usar se a AGPL do Redis pesar, por exemplo num deploy ou fork comercial |
| Containers locais | Docker Engine + Docker Compose; o Docker Desktop vale para uso pessoal, educacional e em empresas pequenas | Apache 2.0 (Engine e Compose); o Docker Desktop é grátis só para empresas com menos de 250 funcionários **e** menos de US$ 10 milhões de faturamento | Para quem não se enquadra: Podman ou Rancher Desktop (Apache 2.0), que rodam o mesmo `docker-compose.yml` |
| Imagens da Api, do Worker e do painel ([ADR 0014](0014-sistema-inteiro-com-um-comando.md)) | `mcr.microsoft.com/dotnet/sdk`, `aspnet` e `runtime` 10.0; `node:24-alpine` só para o build; `nginxinc/nginx-unprivileged:alpine` para servir o painel | MIT (.NET e Node.js) / BSD-2 (nginx) e Apache 2.0 (os arquivos da imagem) | Caddy (Apache 2.0), também gratuito. O nginx sem root é a imagem oficial mais usada para servir um site estático |
| Mensageria (servidor) | RabbitMQ (imagem `rabbitmq:4-management`) | MPL 2.0 | — |
| ORM e consultas | EF Core (`Microsoft.EntityFrameworkCore.SqlServer`; `Microsoft.EntityFrameworkCore.Design` e a ferramenta `dotnet-ef` só para migrations), Dapper | MIT / Apache 2.0 | — |
| Validação | FluentValidation (com `FluentValidation.DependencyInjectionExtensions`) | Apache 2.0 | — |
| Logs estruturados | `Serilog.AspNetCore` (traz o sink de console e o formatador JSON compacto) | Apache 2.0 | — |
| Health checks | `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore` (SQL Server) e checks próprios de RabbitMQ (`RabbitMQ.Client`) e Redis (`StackExchange.Redis`) | MIT / Apache 2.0 ou MPL 2.0 / MIT | Pacotes `AspNetCore.HealthChecks.*` (Apache 2.0): gratuitos, mas sem versão nova desde 2024, compilados contra o `StackExchange.Redis` 2.x e trazendo um `Microsoft.Data.SqlClient` antigo |
| Documentação da API | `Microsoft.AspNetCore.OpenApi` (documento) + `Swashbuckle.AspNetCore.SwaggerUI` (só a interface) | MIT | Scalar (MIT): também gratuito. O Swagger UI ficou por ser a interface que avaliadores reconhecem |
| Autenticação | Login próprio ([ADR 0009](0009-login-proprio-com-jwt.md)) com `Microsoft.AspNetCore.Authentication.JwtBearer` (validação do JWT), `Microsoft.IdentityModel.JsonWebTokens` (emissão) e `Microsoft.Extensions.Identity.Core` (só o hash de senha). O `Microsoft.IdentityModel.Tokens` depende do `Microsoft.Bcl.Cryptography`, e o projeto fixa a versão 10.0.16 porque a mínima pedida (10.0.2) tem uma vulnerabilidade conhecida. A referência direta sai quando ele pedir uma versão corrigida | MIT | Auth0 e Microsoft Entra ID (gratuidade com limites, e exigem conta de quem avalia) |
| Front-end | Angular, com `@angular/material` e `@angular/cdk` (componentes visuais), `rxjs` e `tslib` | MIT / Apache 2.0 (`rxjs`) / 0BSD (`tslib`) | PrimeNG e Bootstrap (também gratuitos): o Material é mantido pela equipe do Angular e acompanha as versões dele |
| Ícones do front-end | Desenhos do Material Icons, copiados para `web/src/app/icons.ts` | Apache 2.0 | Fonte de ícones do Google: exigiria chamar outro site ou mais um pacote |
| Ferramentas do front-end (não vão para o navegador) | `typescript`, `@angular/build`, `@angular/cli`, `@angular/compiler-cli`, `vitest`, `jsdom`, `eslint`, `@eslint/js`, `angular-eslint`, `typescript-eslint`, `prettier` | MIT / Apache 2.0 (`typescript`) | — |
| CI | GitHub Actions | Grátis em repositório público | — |
| Deploy da demonstração ([ADR 0015](0015-demonstracao-publica-no-azure.md)) | Actions `azure/login` (OIDC) e `Azure/static-web-apps-deploy`; Bicep (`infra/main.bicep`), compilado pelo Azure CLI | MIT | Terraform (BUSL desde 2023) e OpenTofu (MPL 2.0): gratuitos, mas o Bicep não precisa guardar estado em lugar nenhum |
| Registro das imagens | GitHub Container Registry (`ghcr.io`), com as imagens públicas | Grátis para imagens públicas | Azure Container Registry: não tem plano gratuito |
| Relatório de cobertura local | ReportGenerator (ferramenta `dotnet-reportgenerator-globaltool`) | Apache 2.0 | — |

### Banco de dados
| Ambiente | Escolha | Limites |
|---|---|---|
| Desenvolvimento e testes | SQL Server **Developer** (imagem Docker) | Grátis e com todos os recursos, mas **proibido em produção** |
| Produção (opção 1) | **Azure SQL Database, oferta gratuita** | 100.000 vCore-segundos, 32 GB de dados e 32 GB de backup por banco por mês, até 10 bancos por assinatura. Ao estourar, o banco pausa até o mês seguinte se essa opção for escolhida ([docs](https://learn.microsoft.com/azure/azure-sql/database/free-offer)) |
| Produção (opção 2) | SQL Server **Express 2025** (o dev usa a imagem 2022 Developer; alinhar as versões na história de deploy) | 50 GB por banco no 2025 (10 GB no 2022), 1.410 MB de buffer pool e o menor entre 1 socket e 4 núcleos ([edições](https://learn.microsoft.com/sql/sql-server/editions-and-components-of-sql-server-2025)) |

### Deploy (planos gratuitos)
| Peça | Serviço | Limites do plano gratuito |
|---|---|---|
| API e Worker | **Azure Container Apps** (plano de consumo) | Por assinatura e por mês: 180.000 vCPU-segundos, 360.000 GiB-segundos e 2 milhões de requisições ([cobrança](https://learn.microsoft.com/azure/container-apps/billing)). Com escala até zero, a primeira requisição depois de um tempo parado é lenta |
| Front-end Angular | **Azure Static Web Apps** (Free) | 100 GB de banda por mês sem cobrança extra, 250 MB por ambiente, 2 domínios customizados e sem SLA ([cotas](https://learn.microsoft.com/azure/static-web-apps/quotas)) |
| RabbitMQ | **CloudAMQP, plano Little Lemur** (o Azure não tem RabbitMQ gerenciado grátis) | 1 milhão de mensagens por mês, 20 conexões, 100 filas e 10.000 mensagens enfileiradas. Filas paradas são apagadas em 28 dias ([preços](https://www.cloudamqp.com/plans.html)) |
| Redis | **Upstash, plano Free** (o Azure Cache for Redis não tem plano grátis) | 256 MB de dados, 500 mil comandos por mês e 1 banco por conta ([preços](https://upstash.com/pricing/redis)) |
| Banco | Azure SQL Database, oferta gratuita | Veja a tabela de banco acima |

Os limites foram conferidos em 2026-12-01 nas páginas oficiais, e de novo em 2026-12-04 na issue 76. Eles podem mudar. O [ADR 0015](0015-demonstracao-publica-no-azure.md) explica como cada peça fica dentro da cota, e por que o Container Apps, a única que cobra o excedente, tem uma trava própria.

## Consequências
- Fica mais fácil: qualquer pessoa clona, roda e publica sem custo, sem cadastrar cartão em licença de biblioteca e sem risco jurídico. Cada dependência nova passa por um critério objetivo.
- Fica mais difícil: implementar mensageria e outbox sem framework dá mais trabalho, embora mostre domínio do assunto. A demo publicada tem limites de uso e cold start. A peça que estourar a cota para até o mês seguinte.
- Revisitar se: um plano gratuito listado acabar ou mudar de forma relevante (trocar de provedor, não pagar), uma biblioteca escolhida mudar de licença, ou o projeto deixar de ser só portfólio.
