# Comece aqui

Passo a passo para colocar o Claude Code para tocar o StockFlow como um projeto real. Leva de 30 a 60 minutos, a maior parte esperando downloads.

## 1. Coloque a pasta no lugar
Extraia este zip em uma pasta curta e **fora do OneDrive**, por exemplo `C:\Projetos\stockflow`. O OneDrive sincronizando `bin/`, `obj/` e `node_modules/` deixa tudo lento.

## 2. Instale as ferramentas
Abra o PowerShell na pasta do projeto e rode:
```powershell
powershell -ExecutionPolicy Bypass -File .\setup\instalar-ferramentas.ps1
```
O script instala (ou pula, se já tiver): Git, GitHub CLI, .NET 10 SDK, Node.js LTS, Docker Desktop, VS Code, Azure CLI, Claude Code, os language servers de C# e TypeScript, `dotnet-ef` e o Angular CLI. Também configura o Git e faz o login no GitHub com as permissões que o projeto precisa.

Depois:
- abra o **Docker Desktop** uma vez e aceite os termos. Se ele pedir para ativar o WSL 2, aceite e reinicie o PC;
- se o script disser que algo "não foi encontrado", feche o terminal, abra um novo e rode o script de novo.

## 3. Abra o Claude Code e faça login
Em um terminal **novo**, na pasta do projeto:
```powershell
claude
```
Entre com a sua conta do Claude (Pro). Quando ele perguntar se você confia na pasta, confirme: é isso que libera as configurações de `.claude/`.

## 4. Instale os plugins
Dentro do Claude Code, um por vez:
```
/plugin install csharp-lsp@claude-plugins-official
/plugin install typescript-lsp@claude-plugins-official
/plugin install commit-commands@claude-plugins-official
/plugin install pr-review-toolkit@claude-plugins-official
```
Escolha o escopo **project** quando ele perguntar. Assim a configuração vai junto com o repositório. Depois rode `/reload-plugins`.

| Plugin | Para que serve |
|---|---|
| `csharp-lsp` | O Claude vê erros de compilação de C# na hora em que edita, sem precisar rodar o build |
| `typescript-lsp` | O mesmo para o Angular/TypeScript |
| `commit-commands` | `/commit` e `/commit-push-pr` para commits e PRs no padrão |
| `pr-review-toolkit` | Revisão de PR com agentes especializados (testes, erros, qualidade). Use nos PRs maiores |

Não instale plugins demais: cada um ocupa espaço no contexto do Claude e consome o seu limite de uso.

## 5. Dê o pontapé inicial
Copie o texto de `docs/ai/prompts/00-kickoff-sprint-0.md` (a parte depois da linha `---`) e cole no Claude Code. Ele vai:
- mostrar o plano e esperar o seu ok;
- criar o repositório `frankiwillian/stockflow` no GitHub, as labels, o quadro Scrum e a proteção da `main`;
- criar as issues do Sprint 0.

Depois pode apagar este arquivo: `git rm COMECE-AQUI.md`.

## 6. O ritmo do dia a dia
| Comando | Quando usar |
|---|---|
| `/daily` | Ao começar o dia: o que foi feito, o que está em andamento, impedimentos |
| `/next-task` | Para pegar a próxima história. Ele para duas vezes para você: para aprovar o plano e para revisar o PR |
| `/clear` | **Entre uma história e outra.** Economiza o seu limite de uso e deixa o Claude mais preciso |
| `/adr <título>` | Quando surgir uma decisão técnica importante |
| `/sprint-review N` | No fim da semana: métricas, review e a sua retrospectiva |
| `/sprint-planning N` | Para abrir o próximo sprint |
| `/usage` | Para ver quanto do seu limite do plano Pro você já usou |

## 7. O que faz este projeto valer na entrevista
- **Você aprova o plano e faz o merge.** Leia cada PR antes de fazer o merge. Em entrevista vão perguntar "por que você fez assim?" sobre qualquer parte do código.
- **Corrija o Claude quando discordar** e deixe isso registrado: no comentário de plano da issue e na seção "Uso de IA" do PR. É isso que mostra que você conduz a IA, e não o contrário.
- **Escreva a retrospectiva com as suas palavras.** O `/sprint-review` espera as suas respostas de propósito.
