# Architecture Decision Records (ADRs)

Cada decisão técnica relevante do StockFlow fica registrada aqui: o contexto, as opções avaliadas e o motivo da escolha. Crie novos ADRs com a skill `/adr <título>`.

## Índice
| Nº | Decisão | Status |
|---|---|---|
| [0001](0001-clean-architecture-ddd.md) | Clean Architecture com DDD | Aceito |
| [0002](0002-dotnet-10-lts.md) | .NET 10 (LTS) como plataforma | Aceito |
| [0003](0003-dependencias-licencas-projeto-gratuito.md) | Dependências, licenças e a regra "projeto 100% gratuito" | Aceito |
| [0004](0004-cqrs-com-mediator-proprio.md) | CQRS com mediator próprio na camada Application | Aceito |
| [0005](0005-leituras-com-dapper.md) | Leituras com Dapper na conexão do DbContext | Aceito |
| [0006](0006-mensageria-retry-e-dead-letter.md) | Mensageria: topologia do RabbitMQ, retry e dead-letter | Aceito |
| [0007](0007-outbox-transacional.md) | Outbox transacional e publicação pelo Worker | Aceito |
| [0008](0008-consumidores-idempotentes-reserva-assincrona.md) | Consumidores idempotentes e reserva de estoque assíncrona | Aceito |
| [0009](0009-login-proprio-com-jwt.md) | Login próprio com JWT e refresh token rotativo | Aceito |
| [0010](0010-multiempresa-por-coluna.md) | Multiempresa com uma coluna por registro | Aceito |
| [0011](0011-recalculo-noturno-com-hangfire.md) | Recálculo noturno com Hangfire | Aceito |
| [0012](0012-cache-de-consultas-com-redis.md) | Cache de consultas com Redis | Aceito |
| [0013](0013-sessao-no-front-end.md) | Sessão no front-end: token na memória e renovação única entre as abas | Aceito |
| [0014](0014-sistema-inteiro-com-um-comando.md) | Sistema inteiro com um comando: senhas públicas locais e containers em Development | Proposto |
| [0015](0015-demonstracao-publica-no-azure.md) | Demonstração pública no Azure: painel à parte, Api e Worker juntos e trava de custo | Substituído por 0016 |
| [0016](0016-demonstracao-publica-no-render-e-na-monsterasp.md) | Demonstração pública no Render e na MonsterASP, sem cartão em nenhum serviço | Proposto |

## Modelo

```markdown
# <número>. <Título da decisão>

- **Status:** Proposto | Aceito | Substituído por <nº>
- **Data:** AAAA-MM-DD
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
<Problema, restrições e o que motivou a decisão>

## Opções consideradas
1. **<Opção A>**: prós / contras
2. **<Opção B>**: prós / contras

## Decisão
<O que foi escolhido e por quê>

## Consequências
- Fica mais fácil:
- Fica mais difícil:
- Revisitar se:
```
