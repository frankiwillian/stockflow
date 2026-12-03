# 0010. Multiempresa com uma coluna por registro

- **Status:** Proposto
- **Data:** 2026-12-02
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
O StockFlow vai atender várias empresas, e uma nunca pode ver os dados de outra. O vazamento mais provável não é um ataque: é uma consulta nova que alguém escreve sem lembrar do filtro.

Há três caminhos até os dados: o EF Core, o SQL do Dapper, que não passa pelos filtros do EF Core ([ADR 0005](0005-leituras-com-dapper.md)), e o Worker, que recebe eventos de uma fila e não tem token. O projeto também precisa continuar gratuito e subir em poucos minutos.

## Opções consideradas
1. **Um banco, com uma coluna `TenantId` em cada registro**
   - Prós: um banco e uma migration para todas as empresas, e uma empresa nova é só uma linha. Cabe no plano gratuito do Azure SQL.
   - Contras: a separação depende do código. Uma consulta sem filtro mostraria tudo.
2. **Um schema por empresa**
   - Prós: a separação fica mais visível, e dá para exportar uma empresa sozinha.
   - Contras: cada migration roda uma vez por empresa, e o EF Core guarda um modelo por schema. Um erro na escolha do schema vaza do mesmo jeito.
3. **Um banco por empresa**
   - Prós: é a separação mais forte, com backup e restauração por empresa.
   - Contras: criar uma empresa vira provisionar infraestrutura, com custo por banco. O outbox e o Worker teriam de percorrer todos os bancos.

## Decisão
Adotar a **opção 1**, com proteções para o código não depender da memória de ninguém. A regra geral: **sem empresa definida, a operação falha**, em vez de mostrar tudo.

- **A empresa do escopo** fica no `TenantContext`, um por requisição ou mensagem. Na Api, ela vem do token. No Worker, de um header da mensagem. Ela não muda depois de definida.
- **EF Core:** o `TenantId` é uma shadow property, fora do domínio. Um filtro global vale para toda entidade que o tem. Ao salvar, um registro novo recebe a empresa do escopo, e mudar um de outra empresa lança erro.
- **Dapper:** `QueryWithDapperAsync` recusa uma consulta que não use `@TenantId` e preenche o valor sozinho.
- **Eventos:** o outbox grava a empresa do evento, e ela viaja no header `x-stockflow-tenant`, também nas novas tentativas e na `.dead`. Uma mensagem sem empresa vai direto para a `<fila>.dead`.
- **Sem filtro, de propósito:** empresas, usuários e sessões, porque o login acontece antes de haver uma empresa, e o outbox e as marcas de evento processado, porque o Worker cuida de todas. Um teste falha se uma entidade nova não tiver filtro nem entrar nessa lista.
- **Números de pedido:** um contador na linha da empresa, incrementado num só `UPDATE`, no lugar da sequence do banco, que era uma só.
- **Registro de outra empresa responde 404**, igual a um que não existe. Um 403 confirmaria que o id existe.

## Consequências
- Fica mais fácil: criar uma entidade ou um endpoint novo, que já nascem isolados. O teste de isolamento da Api usa a tabela de endpoints da autorização, então um endpoint novo com id entra nele sozinho.
- Fica mais difícil: escrever SQL à mão. A checagem do Dapper só garante que o `@TenantId` aparece na consulta, não que filtra cada tabela dela. Isso fica para a revisão e para os testes de cada leitura. `FromSql` e `SqlQuery` também precisam desse cuidado.
- **`IgnoreQueryFilters` desliga a proteção de leitura.** Hoje só um teste o usa.
- **As chaves estrangeiras não comparam a empresa:** o banco aceitaria um saldo de uma empresa com o produto de outra. Quem impede é o filtro, porque o produto de outra empresa não é encontrado. Por isso, **um consumidor carrega o registro antes de gravar algo a partir do id do evento**. Uma chave composta com a empresa seria a barreira no banco.
- **Um token emitido antes desta versão responde 401**, porque não tem empresa. Renovar com o refresh token resolve.
- **Uma mensagem publicada antes desta versão não tem empresa** e vai para a `.dead`. As filas devem estar vazias na atualização, e o README dá a ordem. Os eventos ainda no outbox ganham a empresa na migration. Para reprocessar uma mensagem antiga da `.dead`, é preciso acrescentar o header.
- **A migration só pode ser desfeita com uma empresa.** Com mais de uma, ela para com um erro e não muda nada, porque os SKUs e os números de pedido podem se repetir.
- **As empresas dividem os recursos:** uma com muitos dados pode deixar as outras mais lentas. Os índices mais usados começam pelo `TenantId`.
- Revisitar se: um cliente exigir os dados num banco separado, ou se for preciso restaurar o backup de uma empresa só. O Row-Level Security do SQL Server seria uma segunda barreira, dentro do banco.
