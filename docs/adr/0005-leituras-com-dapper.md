# 0005. Leituras com Dapper na conexão do DbContext

- **Status:** Proposto
- **Data:** 2026-12-02
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
O projeto usa EF Core para escrever e Dapper para relatórios e consultas pesadas. A curva ABC (S2-04) é a primeira leitura com Dapper, e a situação de reposição (S2-05) vem em seguida. Falta definir de onde vem a conexão.

O EF Core já tem a connection string e uma política de novas tentativas para falhas transitórias (`EnableRetryOnFailure`). O Dapper não tem nenhuma das duas coisas: ele só executa SQL na conexão que recebe.

## Opções consideradas
1. **Conexão do `DbContext`, dentro da estratégia de retry do EF Core**
   - Prós: uma connection string e uma política de retry para o projeto todo, sem classe nova de configuração.
   - Contras: a leitura com Dapper depende do `DbContext`.
2. **Fábrica própria de `SqlConnection`**
   - Prós: as leituras ficam independentes do EF Core.
   - Contras: fica sem retry, ou exige configurar uma segunda política e manter as duas iguais.

## Decisão
Adotar a **opção 1**. As leituras usam `QueryWithDapperAsync` (`Infrastructure/Persistence/DapperQueries.cs`), que roda a consulta na conexão do `DbContext`, dentro da estratégia de execução do EF Core.

- O SQL fica em classes de leitura na Infrastructure (`Persistence/Reports`), atrás de uma interface da Application.
- Uma consulta pode rodar mais de uma vez, então só pode ler.
- O método não serve para uso dentro de uma transação aberta no `DbContext`: a transação não é repassada ao Dapper, e a consulta falharia.
- Testes de arquitetura garantem que Domain e Application não dependem do Dapper, e um teste de integração prova a nova tentativa.

## Consequências
- Fica mais fácil: criar uma leitura nova, que já nasce com a conexão e o retry certos.
- Fica mais difícil: os filtros globais e os interceptors do EF Core não valem para o SQL do Dapper. Na S4-02 (multiempresa), cada consulta precisa filtrar a empresa explicitamente.
- Revisitar se: as leituras forem para uma réplica ou para outro banco, o que pede uma conexão própria.
