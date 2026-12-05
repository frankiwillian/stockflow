# 0014. Sistema inteiro com um comando: senhas públicas locais e containers em Development

- **Status:** Proposto
- **Data:** 2026-12-05
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
Quem avalia o projeto precisa vê-lo funcionando em poucos minutos, só com o Docker ([issue 75](https://github.com/frankiwillian/stockflow/issues/75)). Até a Sprint 5, subir o sistema pedia um `.env` com senhas, connection strings no `dotnet user-secrets`, o .NET, o Node.js e três terminais.

As restrições:

- **Segredos fora do repositório** (CLAUDE.md). A única exceção já aceita é a senha pública dos usuários de teste, que só existem em Development.
- **Usuários de teste e dados de demonstração** só existem em Development (ADR 0009 e issue 78). O build de produção do painel falha se a senha deles aparecer.
- **Quem desenvolve** continua subindo só a infraestrutura e rodando a Api e o Worker com `dotnet run`, com o `.env` que já tem.

## Opções consideradas

### Senhas do SQL Server, do RabbitMQ e do Redis
1. **Senhas públicas como padrão do compose, e o `.env` por cima**
   - Prós: nada a criar depois do clone, e as connection strings dos containers são montadas pelo próprio compose.
   - Contras: qualquer um conhece a senha padrão. Só serve porque as portas ficam presas em `127.0.0.1` e os dados são fictícios.
2. **Senhas geradas na primeira subida**, guardadas num volume
   - Prós: nenhuma senha conhecida.
   - Contras: precisa de um container só para isso e de scripts que montem as connection strings na partida. Não protege mais do que a opção 1 numa máquina em que só o dono acessa as portas.
3. **Manter o `.env` obrigatório**
   - Contras: é justamente o atrito que a história quer tirar.

### Ambiente dos containers
1. **Development, escolhido pelo compose**, com a imagem neutra
   - Prós: as migrations, os usuários de teste, os dados de demonstração e o Swagger funcionam como no `dotnet run`, sem código novo.
   - Contras: a Api mostra o detalhe do `/health/ready` e gera uma chave de token a cada partida.
2. **Um ambiente novo, como "Demo"**
   - Contras: cada regra que hoje olha para Development teria de olhar para os dois, e a issue 76 ainda vai decidir como é a demonstração pública.

## Decisão
Adotar a **opção 1** nas duas questões.

- **Senhas:** o `docker-compose.yml` traz senhas padrão públicas (`StockFlow-local-2026`), e um `.env` continua tendo prioridade. Todas as portas publicadas ficam em `127.0.0.1`.
- **Ambiente:** o compose põe a Api e o Worker em Development e liga os dados de demonstração. As imagens não escolhem ambiente nenhum.
- **Painel:** a imagem usa a configuração `demo` do Angular, que é o build de produção com a lista dos usuários de teste. O `npm run build` continua sendo o de produção e continua falhando se a senha aparecer.
- **Portas:** o painel fica na 8080 e a Api na 8081, para não disputar a 5130 do `dotnet run`.
- **Banco:** a Api do compose usa o banco `StockFlowDemo`, separado do `StockFlow` do desenvolvimento, no mesmo volume.

## Consequências
- **Fica mais fácil:** `git clone` e `docker compose up -d --wait` bastam. O CI faz o mesmo caminho a cada PR.
- **Fica mais difícil:** quem subir o compose numa máquina com as portas abertas para a rede, mudando o `127.0.0.1`, expõe bancos com senha conhecida. O README avisa.
- **Muda o fluxo de quem desenvolve:** `docker compose up -d` sem nomes agora também compila e sobe a Api, o Worker e o painel. Quem roda o código com `dotnet run` sobe só a infraestrutura: `docker compose up -d --wait sqlserver rabbitmq redis`. Senão, um Worker em container disputa as filas e os jobs com o do `dotnet run`.
- **ARM:** não existe imagem ARM do SQL Server. Num Mac com chip Apple ele roda emulado, mais devagar, e num Linux ARM a emulação precisa do `qemu`. O compose deixa isso explícito com `platform: linux/amd64`.
- **Imagens base com tag flutuante:** `sdk:10.0`, `node:24-alpine` e as outras recebem atualizações sozinhas. Por isso o publish das imagens não trata warning como erro: um SDK novo com analisadores novos não quebra a imagem de quem clonar meses depois, e o job `build-test` continua barrando os warnings.
- **Não serve para a internet:** a demonstração pública (issue 76) não pode usar este compose nem estas senhas. Ela precisa de segredos de verdade e de outra forma de mostrar os usuários de teste.
- **Rever** se o compose passar a ser usado fora da máquina de quem avalia.
