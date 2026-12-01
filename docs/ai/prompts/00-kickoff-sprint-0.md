# Prompt inicial: kickoff do projeto (Sprint 0)

> Cole o texto abaixo no Claude Code, aberto na pasta do projeto. Este arquivo fica no repositório como registro de como o projeto começou.

---

Vamos iniciar o projeto StockFlow. Eu sou o Product Owner e o revisor, e você é o dev par. Leia `CLAUDE.md`, `docs/produto/visao.md`, `docs/scrum/backlog.md` e as skills em `.claude/skills/` para entender o projeto e o nosso processo.

Nesta sessão vamos preparar o repositório e o Scrum do Sprint 0. **Antes de executar, me mostre o plano e espere o meu ok.**

1. **Ferramentas**: confira `git --version`, `gh auth status` (precisa dos escopos `workflow` e `project`), `dotnet --list-sdks` (precisa do 10.x), `node --version` e `docker info`. Me diga o que estiver faltando antes de continuar.
2. **Git**: rode `git init -b main` e faça o commit inicial com todos os arquivos do kit: `chore: project kickoff kit`.
3. **Repositório**: crie o repositório público `stockflow` na minha conta com `gh repo create stockflow --public --source . --remote origin --push --description "Gestão de estoque com reposição inteligente (ponto de pedido, EOQ, curva ABC) · .NET 10, Clean Architecture, CQRS, RabbitMQ, Angular, Azure · desenvolvido com Scrum e Claude Code"`. Depois adicione os topics: dotnet, csharp, aspnetcore, clean-architecture, ddd, cqrs, rabbitmq, redis, docker, azure, angular, xunit, scrum, claude-code.
4. **Labels**: crie as labels listadas no topo do backlog, com uma cor por família.
5. **Quadro Scrum**: crie o GitHub Project "StockFlow – Scrum" com `gh project create`, vincule ao repositório com `gh project link` e me diga como deixar a visualização em Board, caso não dê para fazer pelo `gh`.
6. **Proteção da main**: exija pull request antes do merge, sem exigir aprovação (sou o único dev) e valendo também para administradores. O check obrigatório de CI entra depois, na história S0-03.
7. **Sprint 0**: execute o fluxo da skill `/sprint-planning` para o Sprint 0.
8. **Resumo**: me passe os links do repositório, do quadro e das issues do Sprint 0, e a ordem sugerida das histórias.

Depois disso eu rodo `/clear` e `/next-task` para começar a primeira história.
