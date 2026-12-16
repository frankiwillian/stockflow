# Product Backlog: StockFlow

Sprints de **1 semana**. Cada história tem um ID (`S1-02` = Sprint 1, história 2), que entra no título da issue.
Pontos (sp) em Fibonacci: 1, 2, 3, 5, 8.

Labels usadas: `type:feature` `type:chore` `type:docs` `type:test` · `area:domain` `area:api` `area:infra` `area:messaging` `area:frontend` `area:devops` · `sp:1` `sp:2` `sp:3` `sp:5` `sp:8` · `status:blocked`

**Regras do projeto, checadas em todo planning e review de sprint:**
1. **100% gratuito:** toda ferramenta, biblioteca, serviço e alvo de deploy precisa ser gratuito (desenvolvimento, uso e deploy). Cada escolha diz qual é a opção grátis e quais são os limites do plano gratuito.
2. **Feito para o avaliador:** é um projeto de portfólio. Um recrutador ou time técnico precisa rodar, testar e entender o sistema em poucos minutos, sem ajuda. Cada sprint confere se o caminho do avaliador continua simples (um comando para subir, sem configuração obrigatória, telas e API que se explicam).

---

## Sprint 0: Fundação
**Objetivo:** repositório profissional, solução .NET 10 estruturada, infraestrutura local e CI funcionando.

### S0-01 · Solução .NET 10 com Clean Architecture
`type:chore` `area:infra` `sp:3`
Como dev, quero a solução estruturada em camadas para que o domínio fique isolado da infraestrutura.
- [ ] `StockFlow.sln` com os projetos de `src/` e `tests/` descritos no `CLAUDE.md`
- [ ] Referências respeitando a regra de dependência (Domain não referencia ninguém)
- [ ] `Directory.Build.props` com `net10.0`, `Nullable`, `TreatWarningsAsErrors`, `ImplicitUsings`
- [ ] `Directory.Packages.props` (Central Package Management) e `.editorconfig`
- [ ] Teste de arquitetura (NetArchTest ou similar) garantindo que Domain e Application não dependem de Infrastructure
- [ ] `dotnet build` e `dotnet test` passando

### S0-02 · Infraestrutura local com Docker Compose
`type:chore` `area:infra` `sp:2`
- [ ] `docker-compose.yml` com SQL Server, RabbitMQ (com painel de gestão) e Redis, todos com healthcheck
- [ ] `.env.example` documentado. O `.env` real fica fora do Git
- [ ] Seção "Como rodar" no README

### S0-03 · Pipeline de CI no GitHub Actions
`type:chore` `area:devops` `sp:3`
- [ ] Workflow `ci.yml` em PR e push na `main`: restore, build com `-warnaserror` e testes
- [ ] Relatório de cobertura (coverlet + ReportGenerator) publicado como artefato e resumo no PR
- [ ] Badge de CI no README
- [ ] Depois do merge: proteção da `main` exigindo o check de CI verde

### S0-04 · README inicial e primeiros ADRs
`type:docs` `sp:2`
- [ ] README com problema, stack, arquitetura (diagrama Mermaid) e status do projeto
- [ ] ADR 0001: Clean Architecture + DDD
- [ ] ADR 0002: .NET 10 LTS (o .NET 8 perdeu o suporte em nov/2026)
- [ ] ADR 0003: dependências e licenças (MediatR, MassTransit, FluentAssertions)
- [ ] ADR 0003 registra a regra "projeto 100% gratuito", com a alternativa grátis de cada item e os limites dos planos gratuitos
- [ ] `CLAUDE.md` (Regras de trabalho) cita a regra e aponta para o ADR 0003

---

## Sprint 1: Catálogo e estoque
**Objetivo:** cadastrar produtos e movimentar estoque com saldo sempre consistente, persistido em SQL Server.

### S1-01 · Entidade Produto e regras de domínio
`type:feature` `area:domain` `sp:3`
- [ ] `Product` com SKU (value object, único), nome, custo unitário, lead time, nível de serviço, múltiplo de embalagem, demanda manual
- [ ] Invariantes validadas no domínio (custo > 0, lead time ≥ 1, SKU no formato definido)
- [ ] Testes unitários das invariantes

### S1-02 · Movimentação de estoque
`type:feature` `area:domain` `sp:5`
- [ ] `StockItem` com saldo físico, reservado e disponível
- [ ] Entrada, saída e ajuste (com motivo obrigatório) geram `StockMovement` de auditoria
- [ ] Saída maior que o saldo é rejeitada com erro de domínio
- [ ] Testes cobrindo os casos de borda (saldo zero, ajuste negativo, quantidades inválidas)

### S1-03 · Persistência com EF Core e SQL Server
`type:feature` `area:infra` `sp:5`
- [ ] `DbContext` com configurações via `IEntityTypeConfiguration`
- [ ] Concorrência otimista (`rowversion`) no saldo de estoque
- [ ] Migration inicial e aplicação automática em ambiente de desenvolvimento
- [ ] Teste de integração com Testcontainers (SQL Server)

### S1-04 · API de produtos e estoque
`type:feature` `area:api` `sp:5`
- [ ] Endpoints REST: CRUD de produtos, movimentações, consulta de saldo e de histórico (paginado)
- [ ] Validação com FluentValidation e respostas de erro em `ProblemDetails`
- [ ] OpenAPI/Swagger com exemplos
- [ ] Testes de integração com `WebApplicationFactory`

### S1-05 · Observabilidade básica
`type:chore` `area:api` `sp:2`
- [ ] Serilog com logs estruturados e correlation id por requisição
- [ ] Health checks de SQL Server, RabbitMQ e Redis em `/health`

---

## Sprint 2: Pedidos, CQRS e inteligência de reposição
**Objetivo:** receber pedidos de venda e calcular quando e quanto comprar.

### S2-01 · CQRS na camada Application
`type:chore` `area:api` `sp:3`
- [ ] ADR escolhendo entre mediator próprio e alternativa MIT (MediatR descartado pelo ADR 0003)
- [ ] Commands e queries separados, com pipeline de validação e de logging
- [ ] Endpoints do Sprint 1 migrados para o padrão

### S2-02 · Pedido de venda com reserva de estoque
`type:feature` `area:domain` `sp:5`
- [ ] `SalesOrder` com itens e status (Criado, AguardandoEstoque, Reservado, Expedido, Cancelado)
- [ ] Criar o pedido reserva o estoque. Sem saldo, o pedido fica em AguardandoEstoque
- [ ] Expedir baixa o físico e libera a reserva. Cancelar libera a reserva
- [ ] Testes de todas as transições de status

### S2-03 · Cálculos de reposição (estoque de segurança, ponto de pedido, EOQ)
`type:feature` `area:domain` `sp:5`
- [ ] Domain services puros implementando as fórmulas de `docs/produto/visao.md`
- [ ] Testes com `[Theory]` usando valores calculados à mão, incluindo casos de borda (σd = 0, lead time 1, múltiplo de embalagem)
- [ ] Regra de fallback para a demanda manual quando há menos de 30 dias de histórico

### S2-04 · Curva ABC com Dapper
`type:feature` `area:infra` `sp:3`
- [ ] Query SQL otimizada (com índice adequado) calculando o valor de consumo dos últimos 12 meses
- [ ] Classificação ABC no domínio, testada isoladamente
- [ ] Endpoint `GET /reports/abc`

### S2-05 · Endpoint de situação de reposição
`type:feature` `area:api` `sp:2`
- [ ] `GET /replenishment` lista produtos com saldo disponível, PP, ES, EOQ e status (OK, Atenção, Ruptura)

---

## Sprint 3: Mensageria e arquitetura orientada a eventos
**Objetivo:** pedidos, estoque e compras conversando por eventos no RabbitMQ, de forma confiável.

### S3-01 · Infraestrutura de mensageria
`type:chore` `area:messaging` `sp:3`
- [ ] Publisher e consumer genéricos com `RabbitMQ.Client`, exchanges e filas declaradas no startup
- [ ] Retry com backoff e dead-letter queue
- [ ] Projeto `StockFlow.Worker` hospedando os consumidores

### S3-02 · Outbox transacional
`type:feature` `area:messaging` `sp:5`
- [ ] Eventos salvos na mesma transação do agregado e publicados por um processo em background
- [ ] Teste provando que não se perde evento se o RabbitMQ estiver fora no momento do commit

### S3-03 · Fluxo PedidoCriado → reserva de estoque
`type:feature` `area:messaging` `sp:5`
- [ ] Evento `SalesOrderCreated` publicado. O consumidor de estoque reserva os itens
- [ ] Consumidor idempotente (tabela de mensagens processadas)
- [ ] Quando entra estoque, os pedidos em AguardandoEstoque com aquele produto tentam reservar de novo, sem ação manual
- [ ] Teste de integração com Testcontainers (RabbitMQ + SQL Server)

### S3-04 · Alerta de estoque mínimo e sugestão de compra
`type:feature` `area:messaging` `sp:5`
- [ ] Ao cruzar o ponto de pedido, publicar `StockBelowReorderPoint`
- [ ] O consumidor de compras cria uma `PurchaseSuggestion` com quantidade = EOQ (sem duplicar sugestões abertas)
- [ ] Endpoints para listar, aprovar e rejeitar sugestões

---

## Sprint 4: Segurança, multiempresa, cache e jobs
**Objetivo:** sistema pronto para vários clientes, com acesso controlado e recálculo automático.

### S4-01 · Autenticação JWT e perfis
`type:feature` `area:api` `sp:5`
- [ ] Login com emissão de JWT e refresh token
- [ ] Perfis Operador, Comprador e Gestor com policies por endpoint
- [ ] Senhas com hash seguro. Segredo do JWT fora do código
- [ ] Testes de autorização (403/401) nos endpoints

### S4-02 · Multiempresa (multi-tenant)
`type:feature` `area:infra` `sp:5`
- [ ] `TenantId` em todas as entidades, resolvido a partir do token
- [ ] Global query filters do EF Core e validação nas queries Dapper
- [ ] Teste provando que uma empresa não enxerga os dados de outra

### S4-03 · Cache com Redis
`type:feature` `area:infra` `sp:3`
- [ ] Cache do catálogo e do relatório ABC com invalidação ao alterar dados
- [ ] Chave de cache separada por tenant

### S4-04 · Job noturno de recálculo
`type:feature` `area:infra` `sp:5`
- [ ] Hangfire com dashboard protegido
- [ ] Job diário recalculando demanda média, desvio, ES, PP, EOQ e curva ABC de todos os produtos
- [ ] O job cria a sugestão de compra dos produtos no PP ou abaixo dele que não geraram uma: PP que subiu e passou do saldo, ou produto sem movimentação. Sem repetir uma sugestão aberta nem uma já decidida para a mesma falta (limite deixado pela S3-04)
- [ ] Job idempotente e com log do resultado

---

## Sprint 5: Front-end Angular
**Objetivo:** painel web completo para os três perfis.

### S5-01 · Projeto Angular e autenticação
`type:feature` `area:frontend` `sp:5`
- [ ] Projeto em `web/` com a versão estável atual do Angular, standalone components e lint
- [ ] Tela de login, interceptor JWT, guards por perfil, layout com menu
- [ ] O CI roda lint, testes e build do front em cada PR
- [ ] O README diz como subir o painel, com um comando depois da Api

### S5-02 · Telas de produtos e estoque
`type:feature` `area:frontend` `sp:5`
- [ ] Listagem paginada com busca, cadastro e edição de produtos
- [ ] Movimentação de estoque e histórico
- [ ] Status de reposição com destaque visual (OK, Atenção, Ruptura)
- [ ] Testes de componentes das telas desta história

### S5-03 · Pedidos e sugestões de compra
`type:feature` `area:frontend` `sp:5`
- [ ] Criar e acompanhar pedidos
- [ ] Aprovar e rejeitar sugestões de compra
- [ ] Endpoint de listagem de pedidos, paginado e com filtro por status
- [ ] Testes de componentes das telas desta história

### S5-04 · Dashboard do gestor
`type:feature` `area:frontend` `sp:3`
- [ ] Curva ABC (gráfico), itens em risco de ruptura, valor total em estoque
- [ ] Testes de componentes das telas principais

---

## Sprint 6: Cloud e entrega
**Objetivo:** sistema publicado só em planos gratuitos, sem cartão em nenhum serviço, com deploy automático e uma experiência pensada para o avaliador: clonar, subir com um comando e entender o sistema em poucos minutos, ou abrir a demo sem instalar nada.

### S6-01 · Imagens Docker de produção
`type:chore` `area:devops` `sp:5`
- [ ] Dockerfiles multi-stage para Api, Worker e Web
- [ ] `docker compose up` sobe o sistema inteiro com dados de demonstração
- [ ] Zero configuração: funciona logo após o `git clone`, sem criar `.env` nem instalar nada além do Docker
- [ ] Do clone à tela com dados em até 5 minutos numa máquina comum (tempo medido e citado no README)
- [ ] Health checks prontos para container: `/health/live` (sem checar dependências) e `/health/ready` (com os checks, resultado guardado por alguns segundos e detalhe restrito fora do ambiente local)

### S6-02 · Deploy gratuito com CD
`type:chore` `area:devops` `sp:8`
- [ ] Infra só em planos gratuitos e sem cartão em nenhum serviço (Render, MonsterASP.NET, CloudAMQP e Upstash, [ADR 0016](../adr/0016-demonstracao-publica-no-render-e-na-monsterasp.md)). Custo mensal zero, com os limites de cada plano documentados
- [ ] Deploy automático a cada merge na `main`. O único segredo do workflow, o deploy hook, fica num ambiente do GitHub que só a `main` usa e só publica outra versão da imagem da demonstração
- [ ] Ambiente de demonstração com usuários de teste para cada perfil
- [ ] Sem ninguém usando, o sistema dorme e não gasta a cota. O primeiro acesso depois disso funciona, e a tela avisa que pode demorar
- [ ] Nenhuma peça pode gerar cobrança: ao estourar a cota do mês, ela para

### S6-03 · Dados de demonstração
`type:feature` `area:infra` `sp:2`
- [ ] Seed com empresa fictícia, cerca de 50 produtos e 6 meses de vendas simuladas, para a curva ABC e os alertas aparecerem de verdade

### S6-04 · README final e vitrine do projeto
`type:docs` `sp:3`
- [ ] README que abre com "Rodando em 5 minutos" (comando único, usuários de teste e o que olhar primeiro) e o link da demo
- [ ] README com GIF do sistema, diagrama de arquitetura, decisões técnicas (links dos ADRs), cobertura de testes e seção "Como usei IA no desenvolvimento"
- [ ] Roteiro curto para o avaliador: o que testar na demo (ponto de pedido, curva ABC, alertas) e onde está cada conceito no código
- [ ] Validação com alguém de fora do projeto, que consiga rodar e entender o sistema sem ajuda
- [ ] `docs/ai-workflow.md` completo, com aprendizados de todos os sprints
- [ ] Release `v1.0.0` com notas geradas a partir dos PRs
