# 0013. Sessão no front-end: token na memória e renovação única entre as abas

- **Status:** Aceito
- **Data:** 2026-12-03
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
O login da Api devolve dois tokens ([ADR 0009](0009-login-proprio-com-jwt.md)): o de acesso, que vale 15 minutos, e o de renovação, que vale 7 dias e é trocado a cada uso. O painel precisa guardar os dois, e a pessoa não pode ter de entrar de novo a cada recarga da página.

Dois cuidados vêm do ADR 0009. Um token de renovação usado duas vezes encerra a sessão, e as abas do navegador dividem o mesmo token. Para sair, é preciso um token de acesso válido.

Além disso, um script malicioso que rode na página lê tudo o que o código do painel consegue ler.

## Opções consideradas
1. **Acesso na memória e renovação no `localStorage`, com uma política que só deixa rodar os scripts do site**
   - Prós: a Api não muda, a sessão sobrevive à recarga e vale para todas as abas, e funciona com o painel e a Api em domínios diferentes.
   - Contras: se um script malicioso passar pela política, ele lê o token de renovação.
2. **Token de renovação num cookie `HttpOnly`**
   - Prós: nenhum script lê o token.
   - Contras: muda a Api e pede proteção contra requisições forjadas (CSRF). No deploy gratuito, o painel e a Api tendem a ficar em domínios diferentes, e os navegadores costumam bloquear cookies de outro site. Um script malicioso ainda poderia usar a sessão enquanto a página está aberta.
3. **Os dois tokens só na memória**
   - Prós: nada fica gravado.
   - Contras: cada recarga e cada aba nova pedem o login.

## Decisão
Adotar a **opção 1**.

- **O que fica gravado:** o token de renovação, o nome e o perfil. O token de acesso nunca sai da memória da aba.
- **Só scripts do site:** o `index.html` traz uma Content-Security-Policy que bloqueia scripts de outro endereço e os escritos na própria página. O build falha se essa política sumir.
- **Uma renovação por vez:** dentro da aba, as chamadas esperam a mesma renovação. Entre as abas, a troca acontece dentro de uma trava do navegador (Web Locks), e o token é lido depois de obter a trava.
- **Quando renovar:** 30 segundos antes do fim, medidos pela duração que o token declara, e não pela hora do computador, que pode estar errada. Se a Api recusar um token que parecia bom, a chamada é repetida uma vez com outro.
- **Quando a sessão acaba:** só quando a Api recusa a renovação. Com a Api fora do ar, a sessão fica, e a pessoa vê o erro.
- **Sair:** o painel renova o token, se preciso, avisa a Api e apaga o que está gravado. As outras abas percebem e saem juntas. Sair, perder a sessão ou trocar de pessoa em outra aba recarrega a página inteira, para não sobrar na memória nada de quem estava antes.
- **Perfil:** o menu e as rotas escondem o que a pessoa não pode usar, pela tabela da [visão do produto](../produto/visao.md#perfis-de-acesso). Isso é conveniência. Quem autoriza é a Api, em toda chamada.

## Consequências
- Fica mais fácil: criar as próximas telas, que chamam a Api sem saber de tokens.
- Fica mais difícil: usar algo de outro endereço (fonte, script, mapa). É preciso liberar na política.
- **Um script malicioso que rode na página lê o token de renovação.** A política reduz essa chance, e o Angular escapa os textos que exibe. Se o ladrão e a pessoa usarem o mesmo token, a Api percebe e encerra a sessão.
- **Sair com a Api fora do ar apaga só o que está no navegador.** A sessão na Api vence sozinha em até 7 dias.
- **Fechar ou recarregar a página no meio de uma renovação, ou perder a resposta dela na rede,** pode perder o token novo, e a pessoa entra de novo. Se isso incomodar, a saída é a Api aceitar o token anterior por alguns segundos.
- **Sem HTTPS, a trava não existe**, exceto em `localhost`. As abas passam a depender da recusa da Api para renovações simultâneas (409), que o painel tenta de novo, e ainda podem perder a sessão. O deploy usa HTTPS.
- **Fica para a história de deploy:** liberar o endereço da Api na política, se ele for outro, e enviar por header a proibição de abrir o painel dentro de outro site (`frame-ancestors`), que não funciona no HTML.
- Revisitar se: o painel e a Api ficarem no mesmo domínio, o que torna o cookie `HttpOnly` viável.
