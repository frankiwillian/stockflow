---
name: adr
description: Registra uma decisão de arquitetura (ADR) em docs/adr. Use quando uma história exigir uma escolha técnica estrutural (biblioteca, padrão, banco, estratégia de mensageria, deploy etc.).
argument-hint: [título da decisão]
---

# Novo ADR: $ARGUMENTS

1. Veja o maior número em `docs/adr/` e use o próximo, com 4 dígitos (`0004`).
2. Crie `docs/adr/<número>-<slug-do-título>.md` com o modelo de `docs/adr/README.md`.
3. Preencha com fatos, não com propaganda:
   - **Contexto**: o problema e as restrições (prazo, custo, licença, tamanho do time, requisitos das vagas que o projeto quer demonstrar);
   - **Opções consideradas**: pelo menos 2, cada uma com prós e contras;
   - **Decisão**: o que foi escolhido e por quê;
   - **Consequências**: o que fica mais fácil, o que fica mais difícil e o que precisaria mudar para rever a decisão.
4. Antes de marcar como "Aceito", mostre o rascunho ao Franklin. **A decisão é dele.** Registre como autor: "Franklin Ribeiro (com apoio do Claude Code)".
5. Adicione o ADR ao índice em `docs/adr/README.md`.
