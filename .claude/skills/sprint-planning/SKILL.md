---
name: sprint-planning
description: Cria no GitHub o milestone, as labels, as issues e os cards do quadro Scrum de um sprint a partir do backlog.
disable-model-invocation: true
argument-hint: [número-do-sprint]
---

# Sprint Planning do Sprint $ARGUMENTS

1. Leia a seção "Sprint $ARGUMENTS" em `docs/scrum/backlog.md`: objetivo e histórias.
   **Checagem das regras do projeto** (topo do backlog). Para cada história, avalie:
   - **100% gratuito:** toda ferramenta, biblioteca, imagem, serviço ou alvo de deploy citado é gratuito para desenvolvimento, uso e deploy? Confira a licença atual, que pode ter mudado. Se algo for pago ou tiver limite relevante no plano grátis, aponte a alternativa gratuita.
   - **Feito para o avaliador:** a história mantém o caminho do avaliador simples (um comando para subir, sem configuração obrigatória nova, API e telas que se explicam)? Se ela adicionar atrito, anote o que precisa ser compensado até a Sprint 6. Não reorganize sprints por isso.
   Leve os achados para as notas técnicas da issue (passo 4) e para o resumo ao Franklin (passo 7).
2. **Labels**: garanta que existem todas as labels listadas no topo do backlog (`gh label list`, e `gh label create <nome> --color <hex> --force` para as que faltarem). Use uma cor por família: type, area, sp, status.
3. **Milestone**: se ainda não existir `Sprint $ARGUMENTS`, crie com
   `gh api repos/{owner}/{repo}/milestones -f title="Sprint $ARGUMENTS" -f description="<objetivo do sprint>" -f due_on="<hoje + 7 dias>T23:59:00Z"`.
4. **Issues**: para cada história do sprint, procure uma issue que já tenha o ID no título (`gh issue list --search "<ID> in:title" --state all`). Se não houver, crie:
   - título: `[<ID>] <título da história>`
   - corpo no formato de `.github/ISSUE_TEMPLATE/user-story.md`: história, critérios de aceite como checklist, notas técnicas relevantes de `docs/produto/visao.md` e os story points
   - labels da história e milestone `Sprint $ARGUMENTS`
5. **Quadro**: adicione cada issue ao Project "StockFlow – Scrum" com `gh project item-add <número> --owner <owner> --url <url-da-issue>`. Descubra o número com `gh project list --owner <owner>`.
6. **Registro do sprint**: crie `docs/scrum/sprints/sprint-$ARGUMENTS.md` com Sprint Goal, datas, lista de issues (links) total de story points comprometidos e uma seção "Checagem das regras" com o resultado do passo 1. Deixe as seções "Review" e "Retrospectiva" vazias.
   Commit em uma branch `chore/sprint-$ARGUMENTS-planning`, abra o PR e peça ao Franklin para fazer o merge.
7. Mostre ao Franklin: objetivo do sprint, issues criadas (com links), total de pontos e a ordem sugerida de execução, considerando as dependências entre as histórias, e o resultado da checagem das regras (o que é gratuito, o que tem limite, o que adiciona atrito para o avaliador).
