# 0011. Recálculo noturno com Hangfire

- **Status:** Proposto
- **Data:** 2026-12-03
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
A sugestão de compra nasce de um evento: o saldo chegou ao ponto de pedido. Um produto que fica abaixo do PP sem nenhuma movimentação nunca gera esse evento. Isso acontece quando o PP sobe e passa do saldo, ou quando o produto nunca teve estoque. Alguém precisa conferir todos os produtos de tempos em tempos.

Três decisões vêm juntas: o que roda o job, o que ele grava e quem acessa o painel dos jobs. O projeto precisa continuar gratuito, e quem avalia precisa rodar o job na hora, sem esperar a noite.

## Opções consideradas
### O que roda o job
1. **Hangfire, com o SQL Server que já existe**
   - Prós: traz agenda, novas tentativas e um painel com o botão de rodar na hora. O job pendente fica no banco, então uma queda do Worker não o perde.
   - Contras: quatro pacotes a mais, e o `Newtonsoft.Json` que eles pedem, e as tabelas deles no banco. O Worker consulta o banco a cada 2 s.
2. **Um `BackgroundService` com um temporizador**
   - Prós: nenhum pacote novo.
   - Contras: a agenda perdida, as novas tentativas, a trava entre dois Workers e o painel teriam de ser escritos aqui.
3. **Quartz.NET** (Apache 2.0)
   - Prós: agenda mais flexível.
   - Contras: não traz painel, que é o que deixa quem avalia rodar o job.

### Quem acessa o painel
1. **O perfil Gestor**
   - Prós: nenhum acesso novo.
   - Contras: o painel mostra e controla os jobs de **todas** as empresas, e um gestor é de uma só. Além disso, a página abre no navegador, que não envia o JWT.
2. **Um usuário de operação, só do painel**
   - Prós: nenhuma empresa controla os jobs de outra.
   - Contras: mais um usuário e uma senha para configurar.

## Decisão
Adotar o **Hangfire**, só com os pacotes open source, e um **usuário de operação** para o painel.

- **Quem faz o quê:** o Worker executa os jobs, e a Api mostra o painel em `/jobs`. Os dois usam as mesmas tabelas, no schema `HangFire`.
- **Um job por empresa:** às 2h de Brasília (05:00 UTC), um job cria um para cada empresa. A falha de uma não para as outras, e só ela é tentada de novo, até 5 vezes. Cada job roda no próprio escopo, com a empresa definida ([ADR 0010](0010-multiempresa-por-coluna.md)).
- **Mesma conta da tela:** o job usa o mesmo cálculo da situação de reposição e da curva ABC, então a sugestão e a tela não divergem.
- **O que fica gravado:** uma linha por produto em `ProductIndicators`, com a demanda média, o desvio, ES, PP, EOQ, a classe ABC e a data do cálculo. Ela é substituída a cada noite.
- **Quem lê o que fica gravado:** só a classe ABC em `GET /api/replenishment`, com a data dela. ES, PP, EOQ e o relatório ABC continuam calculados na hora, porque um número de ontem faria o comprador decidir errado.
- **Sem repetir sugestão:** uma decisão do comprador vale até a próxima entrada de mercadoria ou ajuste positivo do produto. Até lá, é a mesma falta.
- **Rodar de novo não muda nada além dos números:** a chave da tabela é o produto, e o índice único aceita uma sugestão aberta por produto. O job lê as decisões antes do saldo, para uma entrada no meio dele não parecer uma falta nova. Se uma venda criar a mesma sugestão durante o job, ele falha com um conflito, e a nova tentativa encontra a sugestão pronta.
- **Evento atrasado:** com o RabbitMQ fora, o job pode criar a sugestão antes de o evento chegar. O consumidor ignora um evento mais antigo que a última sugestão do produto.
- **As tabelas do Hangfire vêm numa migration**, com o script do próprio pacote. Assim, a aplicação não precisa de permissão para criar tabelas, e um banco novo fica pronto num passo só.
- **Acesso ao painel:** HTTP Basic, porque o próprio navegador pede usuário e senha. Em Development, a senha é a pública dos usuários de teste. Fora dele, vem da configuração, e sem ela o painel não existe. São no máximo 10 senhas erradas por minuto por endereço. Os botões exigem o token antifalsificação da página, porque o navegador envia a senha sozinho, até num pedido vindo de outro site.

## Consequências
- Fica mais fácil: criar outro job agendado, já com novas tentativas e painel.
- Fica mais difícil: renomear a classe ou os métodos dos jobs, porque o Hangfire grava esses nomes no banco.
- **Atualizar o Hangfire pode exigir uma migration nova**, quando a versão mudar o schema dele. As notas da versão dizem.
- **O Worker parado à noite não perde o recálculo:** o job roda uma vez quando ele volta.
- **O job lê todos os produtos de uma empresa de uma vez** e grava tudo num só salvamento. Serve para milhares de produtos. Para muito mais, seria preciso dividir em lotes.
- **Excluir um produto leva as sugestões abertas e rejeitadas dele.** Só pode ser excluído um produto que nunca movimentou, e antes deste job ele nunca teria uma sugestão. Com uma aprovada, a Api responde 409, porque a mercadoria pode estar a caminho.
- **O HTTP Basic envia a senha em toda requisição.** Fora de Development, o painel só deve ser aberto por HTTPS.
- **Atrás de um proxy, todos teriam o mesmo endereço**, e quem errasse a senha 10 vezes trancaria o painel para a operação. O deploy precisa configurar os `ForwardedHeaders`, como já diz o [ADR 0009](0009-login-proprio-com-jwt.md).
- **O painel não usa o login das pessoas**, ao contrário do que o ADR 0009 previa, pelo motivo acima.
- **A consulta a cada 2 s mantém o banco acordado.** No Azure SQL gratuito, que pausa sem uso, isso consome a cota do mês, como já faz a publicação do outbox. A história de deploy precisa considerar os dois.
- Revisitar se: uma empresa precisar de outro horário, ou se o histórico dos indicadores virar requisito. Hoje só existe o da última noite.
