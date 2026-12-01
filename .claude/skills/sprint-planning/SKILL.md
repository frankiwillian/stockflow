---
name: sprint-planning
description: Cria no GitHub o milestone, as labels, as issues e os cards do quadro Scrum de um sprint a partir do backlog.
disable-model-invocation: true
argument-hint: [número-do-sprint]
---

# Sprint Planning do Sprint $ARGUMENTS

1. Leia a seção "Sprint $ARGUMENTS" em `docs/scrum/backlog.md`: objetivo e histórias.
2. **Labels**: garanta que existem todas as labels listadas no topo do backlog (`gh label list`, e `gh label create <nome> --color <hex> --force` para as que faltarem). Use uma cor por família: type, area, sp, status.
3. **Milestone**: se ainda não existir `Sprint $ARGUMENTS`, crie com
   `gh api repos/{owner}/{repo}/milestones -f title="Sprint $ARGUMENTS" -f description="<objetivo do sprint>" -f due_on="<hoje + 7 dias>T23:59:00Z"`.
4. **Issues**: para cada história do sprint, procure uma issue que já tenha o ID no título (`gh issue list --search "<ID> in:title" --state all`). Se não houver, crie:
   - título: `[<ID>] <título da história>`
   - corpo no formato de `.github/ISSUE_TEMPLATE/user-story.md`: história, critérios de aceite como checklist, notas técnicas relevantes de `docs/produto/visao.md` e os story points
   - labels da história e milestone `Sprint $ARGUMENTS`
5. **Quadro**: adicione cada issue ao Project "StockFlow – Scrum" com `gh project item-add <número> --owner <owner> --url <url-da-issue>`. Descubra o número com `gh project list --owner <owner>`.
6. **Registro do sprint**: crie `docs/scrum/sprints/sprint-$ARGUMENTS.md` com Sprint Goal, datas, lista de issues (links) e total de story points comprometidos. Deixe as seções "Review" e "Retrospectiva" vazias.
   Commit em uma branch `chore/sprint-$ARGUMENTS-planning`, abra o PR e peça ao Franklin para fazer o merge.
7. Mostre ao Franklin: objetivo do sprint, issues criadas (com links), total de pontos e a ordem sugerida de execução, considerando as dependências entre as histórias.
