# 0001. Clean Architecture com DDD

- **Status:** Proposto
- **Data:** 2026-12-01
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
O núcleo do StockFlow é feito de regras de negócio e cálculos: estoque de segurança, ponto de pedido, lote econômico, curva ABC, reservas e saldo disponível (veja `docs/produto/visao.md`). Essas regras precisam ser testadas de forma isolada e não podem depender de banco, mensageria ou HTTP.

A solução também tem várias peças de infraestrutura (EF Core, Dapper, RabbitMQ, Redis, Hangfire) e dois pontos de entrada: a API e o Worker. É um projeto de portfólio feito por uma pessoa só. A estrutura precisa mostrar boas práticas que as vagas .NET pedem, sem virar cerimônia que trava a entrega semanal.

## Opções consideradas
1. **Camadas tradicionais (Controller → Service → Repository)**
   - Prós: simples e conhecida por todo mundo.
   - Contras: as regras tendem a se espalhar em services "anêmicos", o domínio fica acoplado ao EF Core e testar um cálculo acaba exigindo banco ou mock de repositório.
2. **Clean Architecture com DDD (Domain, Application, Infrastructure, Api/Worker)**
   - Prós: o domínio fica puro e testável e as dependências apontam para dentro. Entidades e value objects (por exemplo `Quantity` e `ServiceLevel`) guardam as invariantes. Trocar a infraestrutura não toca nas regras, e é o padrão mais pedido nas vagas .NET.
   - Contras: há mais projetos e mais mapeamento entre camadas, e o risco de over-engineering em CRUDs simples.
3. **Vertical Slice Architecture**
   - Prós: cada funcionalidade fica num lugar só, com menos abstração e menos arquivos por mudança.
   - Contras: as regras de cálculo, que são compartilhadas por várias funcionalidades, não têm um lugar natural. Também é mais difícil impor fronteiras com testes de arquitetura.

## Decisão
Usar **Clean Architecture com DDD tático** (entidades, value objects, agregados e eventos de domínio quando fizer sentido) em cinco projetos:

- `StockFlow.Domain`: entidades, value objects e cálculos, sem nenhuma dependência de infraestrutura;
- `StockFlow.Application`: casos de uso (commands e queries), validações e as interfaces de que precisa;
- `StockFlow.Infrastructure`: EF Core, Dapper, RabbitMQ, Redis e outbox, implementando as interfaces da Application;
- `StockFlow.Api` e `StockFlow.Worker`: os pontos de entrada, que fazem a composição (DI).

Dentro da Application, os casos de uso ficam organizados por funcionalidade (pasta por feature). Isso traz parte do ganho do Vertical Slice sem perder as fronteiras.

As fronteiras são garantidas por testes de arquitetura com NetArchTest (`tests/StockFlow.UnitTests/Architecture/ArchitectureTests.cs`): o Domain não depende de Application, Infrastructure, Api nem EF Core; a Application não depende de Infrastructure nem de Api; a Infrastructure não depende da Api. Uma violação faz o `dotnet test` falhar e, com ele, o CI. As regras contra a `StockFlow.Api` só passam a valer quando a Api tiver tipos no namespace `StockFlow.Api.*`. Até lá, o grafo de referências entre projetos já impede essas dependências.

## Consequências
- Fica mais fácil: testar as regras de domínio sem banco (TDD nos cálculos), trocar ou somar infraestrutura (por exemplo, Redis por Valkey, ou Dapper ao lado do EF Core) e explicar o projeto numa entrevista.
- Fica mais difícil: funcionalidades simples passam por mais arquivos (command, handler, validator, endpoint), e é preciso disciplina para não colocar regra de negócio no handler.
- Revisitar se: a maior parte das funcionalidades virar CRUD sem regra, caso em que Vertical Slice puro seria mais barato, ou se os testes de arquitetura começarem a precisar de muitas exceções.
