# 0009. Login próprio com JWT e refresh token rotativo

- **Status:** Proposto
- **Data:** 2026-12-02
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
A Api precisa saber quem faz cada coisa e o que cada perfil pode fazer. O front em Angular (Sprint 5) e o dashboard do Hangfire (S4-04) vão usar o mesmo login, e a empresa do usuário (S4-02) vai sair do token.

As restrições são as do projeto: tudo gratuito, e quem avalia precisa entrar em poucos minutos, sem criar conta em lugar nenhum. Cadastro de usuários e recuperação de senha não fazem parte do MVP.

## Opções consideradas
1. **Login próprio:** tabela de usuários, hash com o `PasswordHasher` da Microsoft, JWT e sessões com refresh token
   - Prós: duas tabelas, regras visíveis e testadas, e roda offline. A parte perigosa (hash e assinatura) é de bibliotecas conhecidas.
   - Contras: a rotação do refresh token é código do projeto. Cadastro, troca de senha e segundo fator ficam por fazer.
2. **ASP.NET Core Identity completo**
   - Prós: traz cadastro, bloqueio, confirmação de e-mail e segundo fator prontos.
   - Contras: sete tabelas e fluxos que o MVP não usa. Os tokens dos endpoints prontos não são JWT, então a emissão continuaria sendo nossa.
3. **Provedor externo (Microsoft Entra ID, Auth0 ou Keycloak)**
   - Prós: é o mais seguro para uma empresa, e tira as senhas da aplicação.
   - Contras: os serviços de nuvem exigem conta e configuração de quem avalia, com limites no plano gratuito. O Keycloak é gratuito, mas é mais um container pesado e mais uma configuração.

## Decisão
Adotar a **opção 1**.

- **Access token:** JWT assinado com HMAC-SHA256, válido por **15 minutos**. Leva o id, o nome, o perfil e a sessão. Nada é consultado no banco enquanto ele vale.
- **Refresh token:** 32 bytes aleatórios, válido por **7 dias** e trocado a cada uso. O banco guarda só o SHA-256.
- **Uma linha por sessão.** O token leva o id da sessão, e a linha guarda só o hash do token atual. Um token da sessão que não é o atual já foi trocado: duas pessoas o têm, e a sessão é revogada. Assim, não é preciso guardar o histórico de tokens.
- **Senhas:** PBKDF2 com HMAC-SHA512 e 210 mil iterações, o valor recomendado pela OWASP. Um usuário que não existe custa o mesmo tempo e recebe a mesma resposta que uma senha errada.
- **Limite de tentativas:** 10 logins por minuto por endereço, com o rate limiter do ASP.NET Core.
- **Chave do JWT:** vem de `user-secrets` ou de variável de ambiente (`Jwt:Key`). Sem ela, a Api não sobe, exceto em Development, onde uma chave é gerada a cada execução.
- **Autorização:** uma policy por tipo de ação, e cada endpoint cita a sua. Um endpoint que a esqueça exige login, e um teste falha até alguém decidir quem pode usá-lo.
- **Primeiros usuários:** em Development, um de teste por perfil, com senha pública no README. Nos outros ambientes, o primeiro gestor vem da configuração e só é criado num banco sem usuários.

## Consequências
- Fica mais fácil: rodar e avaliar sem conta em serviço externo, e trocar a emissão do token depois, porque os endpoints só conhecem as policies.
- Fica mais difícil: sair na hora. O logout derruba o refresh token, mas **o access token vale até expirar**, em até 15 minutos. O mesmo vale para uma mudança de perfil.
- **O cliente precisa renovar uma vez por vez.** Duas renovações com o mesmo token dão 409 ou encerram a sessão. Se a resposta de uma renovação se perder na rede, a pessoa entra de novo. O front vai precisar cuidar disso.
- **Para sair, é preciso um access token válido.** Com ele vencido, o cliente renova antes e então sai. Se não fizer isso, o refresh token vale até 7 dias. É um cuidado do front (S5-01).
- **Uma sessão em uso não tem fim:** cada renovação vale por mais 7 dias.
- **O limite de tentativas fica na memória de cada instância e usa o endereço da conexão.** Atrás de um proxy, todos teriam o mesmo endereço. O deploy precisa configurar os `ForwardedHeaders`. Também não há limite por usuário: quem tiver muitos endereços, como uma faixa de IPv6, passa por ele.
- **Um banco de Development não pode ir para produção**, porque tem usuários com senha pública.
- Trocar a chave derruba os access tokens, mas não as sessões: o refresh token continua valendo.
- Revisitar se: o produto precisar de cadastro com e-mail, segundo fator ou login corporativo.
