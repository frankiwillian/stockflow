---
name: next-task
description: Pega a próxima história do sprint atual no GitHub e executa o ciclo completo (plano aprovado, branch, TDD, PR, revisão por IA e CI). Use quando o Franklin pedir para começar a próxima tarefa ou uma issue específica.
disable-model-invocation: true
argument-hint: [número-da-issue]
---

# Ciclo de uma história

O Franklin é o Product Owner e o revisor. Você é o dev par. Siga as etapas em ordem e respeite os dois checkpoints.

## 1. Escolher a issue
- Se o Franklin passou um número (`$ARGUMENTS`), use essa issue.
- Se não passou: ache o sprint atual (o milestone aberto `Sprint N` com o menor N) e liste
  `gh issue list --milestone "Sprint N" --state open --json number,title,labels`.
  Escolha a issue de menor ID de história (`S1-01` antes de `S1-02`) que não tenha `status:blocked`.
- Leia a issue inteira com `gh issue view <n> --comments`. Se ela depende de outra issue ainda aberta, avise e sugira a ordem certa.

## 2. Plano · CHECKPOINT 1
- Explore o código relevante antes de propor qualquer coisa.
- Apresente ao Franklin, de forma curta:
  - o que você entendeu da história e como cada critério de aceite será atendido;
  - os arquivos que vai criar ou alterar;
  - os testes que vai escrever (nomes dos casos);
  - as decisões técnicas e as alternativas descartadas. Se alguma decisão for estrutural, proponha um ADR com `/adr`.
- **Pare e espere a aprovação.** Ajuste o plano se ele pedir.

## 3. Branch e quadro
- `git switch main` e `git pull`
- `git switch -c <tipo>/<n>-<slug-curto>` (tipo: feat, fix, chore, docs, test, refactor)
- Comente o plano aprovado na issue (`gh issue comment <n> --body-file ...`), começando com "Plano aprovado:".
- Mova o card da issue para **In Progress** no Project "StockFlow – Scrum" (`gh project item-list`, `gh project field-list`, `gh project item-edit`).

## 4. Implementar
- Regras de domínio, cálculos e handlers: escreva o teste primeiro, veja falhar, implemente e veja passar.
- Commits pequenos, em Conventional Commits, em inglês, com o número da issue: `feat(stock): add reorder point calculation (#12)`. Mantenha o trailer `Co-Authored-By` do Claude.
- Não amplie o escopo. Se encontrar algo fora da história, anote para virar uma issue nova.

## 5. Verificar
- `dotnet build StockFlow.sln -warnaserror` e `dotnet test --solution StockFlow.sln` precisam passar.
- Se mexeu no front: `cd web && npm test -- --watch=false && npm run build`.
- Se mexeu em infraestrutura: `docker compose up -d` e confira os health checks.
- Confira cada critério de aceite da issue, um por um.

## 6. Pull request
- `git push -u origin HEAD`
- `gh pr create` seguindo `.github/pull_request_template.md`:
  - título em Conventional Commits, por exemplo `feat(stock): reorder point calculation`;
  - corpo com `Closes #<n>`, resumo, critérios de aceite marcados, como testar e a seção "Uso de IA" (o que você fez e o que o Franklin decidiu ou corrigiu no plano);
  - milestone do sprint e as mesmas labels da issue.

## 7. Revisão por IA
- Rode o subagente `code-reviewer` passando o número do PR.
- Publique o resultado no PR com `gh pr comment <pr> --body-file ...`, com o título "🤖 Revisão automática (Claude)".
- Corrija tudo o que estiver em "Deve corrigir", com commits separados. Depois comente no PR o que foi corrigido e o que ficou como sugestão (e por quê).

## 8. CI e entrega · CHECKPOINT 2
- `gh pr checks <pr> --watch`. Se falhar, corrija e repita.
- Mostre ao Franklin: link do PR, resumo em 3 linhas e os pontos que merecem a atenção dele na revisão.
- **Não faça merge.** O merge é do Franklin. Só rode `gh pr merge <pr> --squash --delete-branch` se ele disser explicitamente que você pode fazer o merge.
- Depois do merge: `git switch main`, `git pull` e sugira `/clear` antes da próxima tarefa.
