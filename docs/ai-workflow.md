# Como a IA foi usada neste projeto

O StockFlow foi desenvolvido por **Franklin Ribeiro** usando o **Claude Code** como par de programação, dentro de um processo Scrum. A ideia não foi "pedir um sistema pronto". O objetivo foi trabalhar como um time real, com a IA acelerando a implementação e eu no controle das decisões.

## Divisão de papéis

| Franklin | Claude Code |
|---|---|
| Define o produto, o backlog e as prioridades (Product Owner) | Propõe o plano técnico de cada história |
| Aprova ou ajusta o plano antes de qualquer código | Implementa com TDD, em commits pequenos |
| Toma as decisões de arquitetura (registradas em ADRs) | Abre o PR com descrição e evidências |
| Revisa cada PR e faz o merge | Faz uma revisão independente (subagente revisor) e corrige os apontamentos |
| Conduz a retrospectiva | Gera métricas do sprint (velocidade, PRs, cobertura) |

## O fluxo de cada história
1. `/next-task` escolhe a próxima issue do sprint e apresenta o plano.
2. Eu aprovo ou corrijo o plano.
3. O Claude cria a branch, escreve os testes, implementa e roda build e testes.
4. O PR é aberto com "Closes #n" e uma seção "Uso de IA".
5. Um subagente revisor, que não viu a conversa, comenta no PR. Os problemas apontados são corrigidos.
6. O CI precisa passar. Eu reviso e faço o merge.

## Ferramentas
- **Claude Code** no terminal, com skills do próprio projeto (`.claude/skills/`) e um subagente revisor (`.claude/agents/code-reviewer.md`)
- Plugins: `csharp-lsp` e `typescript-lsp` (o Claude vê erros de compilação enquanto edita), `commit-commands`, `pr-review-toolkit`
- **GitHub CLI** para issues, PRs, milestones e o quadro Scrum no GitHub Projects

## Onde ver as evidências
- Commits com o trailer `Co-Authored-By: Claude`
- Comentários "🤖 Revisão automática (Claude)" nos PRs
- Planos aprovados registrados como comentário em cada issue
- ADRs em `docs/adr/` e sprints em `docs/scrum/sprints/`
- Prompts importantes em `docs/ai/prompts/`

## Diário de aprendizados

| Sprint | Onde a IA mais ajudou | Onde eu precisei corrigir ou decidir | O que mudei no processo |
|---|---|---|---|
| 0 | Estrutura da solução, testes de arquitetura, Docker Compose, CI com cobertura e revisões que acharam falhas (senha nos argumentos do healthcheck) | Regras "100% gratuito" e "feito para o avaliador"; descarte de MediatR, MassTransit e FluentAssertions ([ADR 0003](adr/0003-dependencias-licencas-projeto-gratuito.md)) | A checagem das duas regras entrou nas skills de planning e review |
| 1 | Domínio com testes, persistência, API e observabilidade, e revisões que acharam falhas (health checks sem respeitar o tempo limite) | Formato do SKU, exclusão só sem movimentação, 422 para regra de negócio, Swagger UI e health checks próprios | PR que depende de outro sempre usa a `main` como base, depois que o [#19](https://github.com/frankiwillian/stockflow/pull/19) foi mergeado na branch errada |
| 2 | Mediator próprio, reserva de estoque, cálculos de reposição e curva ABC, com testes escritos antes; e o teste em clone limpo que achou a falha do `localhost` ([#36](https://github.com/frankiwillian/stockflow/issues/36)) | Nova tentativa de reserva, padrões do EOQ, regra do produto que cruza a linha na curva ABC, regra de Ruptura e ordem por urgência | Nada: o processo continua igual |
| 3 | Mensageria com outbox, consumidores idempotentes e sugestão de compra, com testes escritos antes; e a revisão que achou a sugestão para um produto já reabastecido ([#48](https://github.com/frankiwillian/stockflow/pull/48)) | Ordem de atendimento dos pedidos em espera, quando a sugestão de compra nasce e o que a aprovação faz, e deixar o ponto de pedido que sobe para o job noturno | Nada: o processo continua igual |
| 4 | Login, multiempresa, job noturno e cache, com testes escritos antes; a revisão que achou falhas no job ([#58](https://github.com/frankiwillian/stockflow/pull/58)) e no cache ([#59](https://github.com/frankiwillian/stockflow/pull/59)); e o teste em clone limpo que achou a Api caindo ao criar o banco ([#60](https://github.com/frankiwillian/stockflow/issues/60)) | O que cada perfil pode fazer, login próprio, numeração dos pedidos por empresa, acesso próprio para o painel dos jobs e quanto tempo um dado antigo pode durar no cache | Nada: o processo continua igual |
| 5 | O primeiro front-end em Angular do projeto, com testes de componentes e conferência no navegador; as revisões que acharam o produto errado no pedido ([#71](https://github.com/frankiwillian/stockflow/pull/71)) e a movimentação que podia ser repetida ([#70](https://github.com/frankiwillian/stockflow/pull/70)); e o teste em clone limpo que achou a data adiantada na curva ABC ([#73](https://github.com/frankiwillian/stockflow/issues/73)) | Aceite dos ADRs 0001 a 0012 e as escolhas de cada plano, como o gráfico próprio, sem biblioteca, e o valor em estoque fora do cache | Nada: o processo continua igual |
| 6 | | | |
