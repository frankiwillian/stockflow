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

**Entregue:** 5 de 5 issues, 20 de 20 pontos. **Velocidade: 20.** O Sprint Goal foi atingido.

| Issue | História | PR | Pontos |
|---|---|---|---|
| [#60](https://github.com/frankiwillian/stockflow/issues/60) | Api pode cair ao criar o banco se o Worker já estiver rodando | [#68](https://github.com/frankiwillian/stockflow/pull/68) | 2 |
| [#62](https://github.com/frankiwillian/stockflow/issues/62) | [S5-01] Projeto Angular e autenticação | [#69](https://github.com/frankiwillian/stockflow/pull/69) | 5 |
| [#63](https://github.com/frankiwillian/stockflow/issues/63) | [S5-02] Telas de produtos e estoque | [#70](https://github.com/frankiwillian/stockflow/pull/70) | 5 |
| [#64](https://github.com/frankiwillian/stockflow/issues/64) | [S5-03] Pedidos e sugestões de compra | [#71](https://github.com/frankiwillian/stockflow/pull/71) | 5 |
| [#65](https://github.com/frankiwillian/stockflow/issues/65) | [S5-04] Dashboard do gestor | [#72](https://github.com/frankiwillian/stockflow/pull/72) | 3 |

**Pendências:** nenhuma história. A review achou uma data adiantada na curva ABC, que virou a [#73](https://github.com/frankiwillian/stockflow/issues/73).

### Métricas
- PRs com merge: 7 (os 5 da tabela, o [#66](https://github.com/frankiwillian/stockflow/pull/66), do planejamento, e o [#67](https://github.com/frankiwillian/stockflow/pull/67), que aceitou os ADRs).
- Testes do back-end: de 961 para 988. Testes do front: de 0 para 224. Todos passando no CI.
- Cobertura do back-end no [#72](https://github.com/frankiwillian/stockflow/pull/72): 98,2% das linhas (3.226 de 3.284) e 94,3% dos branches (668 de 708). A do front não é medida.
- CI verde na `main`.

### Checagem das regras
**100% gratuito:** ok. Nenhum pacote NuGet, serviço ou imagem Docker entrou na sprint. No CI, entrou a action `actions/setup-node`. Licenças conferidas nos próprios pacotes, na versão instalada, e todas já estão no [ADR 0003](../../adr/0003-dependencias-licencas-projeto-gratuito.md). Nenhum pacote npm ou NuGet tem vulnerabilidade conhecida.

| Pacotes npm novos | Licença |
|---|---|
| Angular 22.3, com `@angular/material`, `@angular/cdk` e as ferramentas de build | MIT |
| `angular-eslint`, `typescript-eslint`, `eslint`, `@eslint/js`, `prettier`, `vitest` e `jsdom` | MIT |
| `rxjs` e `typescript` | Apache 2.0 |
| `tslib` | 0BSD |

O gráfico da curva ABC é próprio, em SVG, e por isso `chart.js` e `ng2-charts` não entraram.

**Feito para o avaliador:** ok. O teste foi feito em 03/12/2026, num clone limpo da `main` (`54624c5`), em Windows 11. Para não mexer no ambiente local, ele usou outras portas e passou senhas e connection strings por variáveis de ambiente, no lugar do `.env` e do `user-secrets`.
- **Tempo:** 105 s do clone à tela de login. As imagens Docker e os pacotes NuGet e npm já estavam em cache, então a primeira vez demora mais.
- **Roteiro do painel web:** os 8 passos do README deram o resultado descrito, no navegador. O pedido passou a Reservado em cerca de 2 s. Os outros roteiros do README não foram repetidos.
- **Primeira subida:** a Api criou o banco com o Worker já rodando, sem a falha da [#60](https://github.com/frankiwillian/stockflow/issues/60).
- **Passos novos:** instalar o Node.js, rodar `npm ci` e `npm start`, e manter um terceiro terminal aberto. A S6-01 compensa, subindo tudo com um comando.
- **Problema:** depois das 21h de Brasília, o período da curva ABC termina na data de amanhã, porque usa dias UTC. Os valores estão certos ([#73](https://github.com/frankiwillian/stockflow/issues/73)).

## Retrospectiva

O Franklin respondeu de forma geral, e não pergunta por pergunta: **"tudo ok, ótimo. Abre a issue da data e já segue para a próxima sprint"**.

- **O que funcionou bem:** tudo ok.
- **O que precisa melhorar:** ele não apontou nada.
- **Ação para a próxima sprint:** nenhuma nova.

Fatos do histórico, que não são opinião dele:
- **Decisões do PO:** aceitou os ADRs 0001 a 0012 depois de revisar todos, e confirmou as escolhas de cada plano, como a forma de guardar a sessão no navegador, o gráfico próprio, sem biblioteca, e o valor em estoque fora do cache.
- **Planos:** os das cinco issues foram aprovados sem ajustes.
- **Revisão automática:** na S5-03, achou que um Enter rápido podia incluir o produto errado no pedido. Na S5-02, achou que a tela podia levar a pessoa a registrar a mesma movimentação duas vezes. As duas foram corrigidas antes do merge.
