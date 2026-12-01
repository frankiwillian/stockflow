---
name: sprint-review
description: Fecha um sprint com review, métricas e retrospectiva, atualiza a documentação e encerra o milestone.
disable-model-invocation: true
argument-hint: [número-do-sprint]
---

# Sprint Review e Retrospectiva do Sprint $ARGUMENTS

## 1. Coletar dados
- Issues do milestone: `gh issue list --milestone "Sprint $ARGUMENTS" --state all --json number,title,state,labels,closedAt`
- PRs com merge no período: `gh pr list --state merged --search "milestone:\"Sprint $ARGUMENTS\"" --json number,title,mergedAt,additions,deletions`
- Calcule: pontos comprometidos, pontos entregues (velocidade), número de PRs, testes adicionados (`git diff --stat` entre o início e o fim do sprint na pasta `tests/`) e a cobertura do último CI, se houver.

## 2. Review
- Liste o que foi entregue, com links dos PRs, e o que ficou pendente.
- Issues abertas: pergunte ao Franklin se vão para o próximo sprint ou voltam para o backlog. Mova conforme a resposta.
- **Checagem das regras do projeto** (topo de `docs/scrum/backlog.md`), sobre o que foi entregue no sprint:
  - **100% gratuito:** liste pacotes NuGet e npm, imagens Docker, serviços e ferramentas adicionados no sprint (por exemplo `git diff <início>..HEAD -- Directory.Packages.props web/package.json docker-compose.yml .github/`) e confirme que todos continuam gratuitos, com a licença atual.
  - **Feito para o avaliador:** siga o caminho de quem avalia, a partir de um clone limpo e com o README, e meça o tempo até ver o sistema funcionando. Liste cada passo manual ou configuração nova que o sprint adicionou.
  - Mostre o resultado ao Franklin. Cada problema vira uma issue nova ou um item na Sprint 6, conforme ele decidir.

## 3. Retrospectiva · ESPERE O FRANKLIN
Faça estas perguntas e **espere as respostas**. A retrospectiva é a voz dele, não a sua:
1. O que funcionou bem neste sprint?
2. O que precisa melhorar?
3. Onde a IA mais ajudou, e onde você precisou corrigir ou decidir algo?
4. Que ação concreta vamos testar no próximo sprint?

## 4. Atualizar documentação
- `docs/scrum/sprints/sprint-$ARGUMENTS.md`: preencha Review (entregas, métricas, checagem das regras) e Retrospectiva (respostas do Franklin, resumidas e fiéis).
- `docs/ai-workflow.md`: preencha a linha do sprint no "Diário de aprendizados".
- README: atualize a seção de progresso do projeto.
- Commit em `docs/sprint-$ARGUMENTS-review`, abra o PR e peça o merge ao Franklin.

## 5. Encerrar
Depois do merge:
- Feche o milestone: `gh api -X PATCH repos/{owner}/{repo}/milestones/<id> -f state=closed`
- Pergunte se ele quer publicar a release `v0.$ARGUMENTS.0` (`gh release create v0.$ARGUMENTS.0 --generate-notes --title "Sprint $ARGUMENTS"`).
- Sugira rodar `/sprint-planning` do próximo sprint.
