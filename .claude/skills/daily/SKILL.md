---
name: daily
description: Resumo rápido do andamento do sprint, no estilo daily (feito, em andamento, impedimentos, próximo passo).
disable-model-invocation: true
---

# Daily

Colete com o `gh` e o `git`, sem alterar nada:
- sprint atual (milestone aberto de menor número) e dias restantes até a data de entrega;
- issues fechadas, em andamento (branch ou PR aberto) e a fazer, com os pontos de cada grupo;
- PRs abertos, com status do CI e se aguardam a revisão do Franklin;
- branch atual e alterações não commitadas.

Responda em no máximo 10 linhas:
- **Feito desde a última daily**
- **Em andamento**
- **Impedimentos** (CI vermelho, PR parado, dependência entre issues)
- **Próximo passo sugerido**
- Burndown simples: `pontos entregues / pontos do sprint`
