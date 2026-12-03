# Sprint 5: Front-end Angular

**Sprint Goal:** painel web completo para os três perfis.

**Datas:** 03/12/2026 a 10/12/2026
**Milestone:** [Sprint 5](https://github.com/frankiwillian/stockflow/milestone/6)
**Quadro:** [StockFlow – Scrum](https://github.com/users/frankiwillian/projects/1)

## Histórias comprometidas

| Ordem | Issue | História | Pontos |
|---|---|---|---|
| 1 | [#60](https://github.com/frankiwillian/stockflow/issues/60) | Api pode cair ao criar o banco se o Worker já estiver rodando | 2 |
| 2 | [#62](https://github.com/frankiwillian/stockflow/issues/62) | [S5-01] Projeto Angular e autenticação | 5 |
| 3 | [#63](https://github.com/frankiwillian/stockflow/issues/63) | [S5-02] Telas de produtos e estoque | 5 |
| 4 | [#64](https://github.com/frankiwillian/stockflow/issues/64) | [S5-03] Pedidos e sugestões de compra | 5 |
| 5 | [#65](https://github.com/frankiwillian/stockflow/issues/65) | [S5-04] Dashboard do gestor | 3 |

**Total comprometido:** 20 story points. As Sprints 1 a 4 entregaram 20, 18, 19 e 18, então o compromisso está no limite da velocidade, e é o primeiro trabalho em Angular do projeto. Se a sprint apertar, a S5-04 é a primeira candidata a passar para a Sprint 6: nenhuma outra história da sprint depende dela, e ela só fica cheia com os dados de demonstração da S6-03. Nesse caso, o Sprint Goal fica incompleto para o Gestor.

**Dependências:** a S5-02, a S5-03 e a S5-04 dependem da S5-01. A #60 é independente e vem primeiro porque remove uma falha no primeiro contato com o projeto.

## Decisões do planning
- **A S5-03 subiu de 3 para 5 pontos.** A Api só busca um pedido pelo id, e acompanhar pedidos exige uma listagem, que entrou nos critérios.
- **A S5-04 também precisa da Api:** o valor total em estoque não existe em nenhum endpoint. É uma soma simples, e a história ficou com 3 pontos.
- **Cada tela nasce com os testes dela.** O critério de testes estava só na S5-04 e entrou também na S5-02 e na S5-03.
- **CI e README do front entraram na S5-01**, para as outras telas já nascerem com lint, testes e build no CI.

## Checagem das regras

**100% gratuito:** nada pago entra na sprint. Licenças conferidas em 03/12/2026, no registro do npm.

| Item | Licença | Situação no ADR 0003 |
|---|---|---|
| Angular 22.3 (`@angular/core` e `@angular/cli`) | MIT | Já registrado |
| `@angular/material` | MIT | Registrar na S5-01, se for usado |
| `angular-eslint` | MIT | Registrar na S5-01 |
| `vitest` e `jsdom` (testes) | MIT | Registrar na S5-01, se forem usados |
| `chart.js` e `ng2-charts` | MIT | Registrar na S5-04, se forem usados |

**Feito para o avaliador:**
- **Ajuda:** o painel mostra o produto funcionando sem Swagger, sem colar token e sem copiar ids. A #60 corrige a primeira subida.
- **Atrito:** o Node.js entra nos pré-requisitos, e o painel precisa de um terceiro terminal. Fica para a S6-01 compensar, subindo tudo com um comando.
- **Cuidado:** os usuários de teste só podem aparecer na tela de login em desenvolvimento. Sem os dados de demonstração da S6-03, as telas começam vazias e precisam dizer o que fazer.

## Review

## Retrospectiva
