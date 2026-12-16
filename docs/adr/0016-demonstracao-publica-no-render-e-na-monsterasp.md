# 0016. Demonstração pública no Render e na MonsterASP, sem cartão em nenhum serviço

- **Status:** Proposto
- **Data:** 2026-12-15
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)
- **Substitui:** [ADR 0015](0015-demonstracao-publica-no-azure.md)

## Contexto
O [ADR 0015](0015-demonstracao-publica-no-azure.md) publicava a demonstração no Azure. Ela não chegou a ir ao ar:

- **O Azure recusou a conta gratuita.** A oferta vale uma vez por pessoa, e a conta Microsoft do Franklin já tinha usado a dela. O único caminho que sobrava era uma assinatura de pagamento por uso.
- **Pagamento por uso quebra a regra do projeto.** Mesmo dentro das cotas e com a trava de custo, o cartão fica cadastrado e pode ser cobrado se algo falhar. Em 2026-12-15, o Franklin reafirmou que o projeto é totalmente gratuito ([ADR 0003](0003-dependencias-licencas-projeto-gratuito.md)): um serviço só serve se não tiver como cobrar.

As outras restrições do ADR 0015 continuam valendo:

- **Quem avalia abre a demonstração com um link,** sem conta e sem instalar nada ([issue 76](https://github.com/frankiwillian/stockflow/issues/76)).
- **O Worker precisa rodar junto com a Api.** É ele que processa o outbox e os jobs ([ADR 0007](0007-outbox-transacional.md) e [ADR 0011](0011-recalculo-noturno-com-hangfire.md)).
- **O SQL Server num container** precisa de processador x86-64 e de pelo menos 2 GB de memória. Nenhum plano gratuito sem cartão oferece isso, então o banco precisa ser gerenciado.

## Opções consideradas

### Onde a demonstração roda
1. **Render (Api, Worker e painel) e MonsterASP.NET (banco)**
   - Prós:
     - nenhum dos dois pede cartão. No Render, passar de um limite gratuito suspende o serviço até o mês seguinte, em vez de cobrar;
     - o Render roda uma imagem do GHCR, publica por um deploy hook e serve o painel como site estático;
     - a MonsterASP oferece um SQL Server gerenciado de graça, com acesso remoto e certificado TLS válido.
   - Contras:
     - o serviço web gratuito do Render tem 0,1 CPU e 512 MB, dorme depois de 15 minutos sem visitas e não tem background worker;
     - no plano gratuito, o banco da MonsterASP fica aberto na internet, sem lista de IPs. Só a senha o protege, e os dados são fictícios;
     - os termos da MonsterASP limitam o plano gratuito a desenvolvimento, testes, aprendizado e avaliação, sem backup e sem garantia de disponibilidade.
2. **Azure com pagamento por uso e a trava de custo do ADR 0015**
   - Prós: o código e a infraestrutura já estavam prontos.
   - Contras: o cartão fica cadastrado, e uma falha da trava gera cobrança. A regra do projeto descarta essa opção.
3. **Hugging Face Spaces**
   - Contras: desde meados de 2026, um Space com Docker exige o plano PRO numa conta pessoal.
4. **Northflank, Koyeb, Oracle Always Free e Google Cloud Run**
   - Contras:
     - todos pedem cartão, e a Koyeb nem tem limite de gastos;
     - a VM gratuita grande da Oracle é ARM, onde o SQL Server não roda, e a x86 tem só 1 GB;
     - o Cloud Run cobra por uso.
5. **Azure for Students**
   - Contras: exige um e-mail de estudante ativo.

### Como a Api e o Worker dividem o serviço
1. **Os dois processos num container só, a imagem `stockflow-demo`**
   - Prós:
     - um serviço gratuito basta;
     - os dois acordam e dormem juntos.
   - Contras:
     - os dois dividem 0,1 CPU e 512 MB;
     - os jobs e o outbox só andam enquanto alguém usa a demonstração, como no ADR 0015.
2. **O Worker como background worker do Render**
   - Contras: não existe no plano gratuito.
3. **O Worker dentro do processo da Api**
   - Contras: muda o código só por causa da hospedagem, e os dois pontos de entrada deixam de ser separados.

### De onde vem o IP do visitante, para o limite de login
1. **Do `True-Client-IP`**
   - Prós: o Render passa pela Cloudflare, que escreve nesse header o IP do visitante e descarta o valor que o visitante mandar.
2. **Do último endereço do `X-Forwarded-For`, como no ADR 0015**
   - Contras: um teste no Render mostrou o `X-Forwarded-For` com o visitante seguido de dois proxies, que mudam a cada requisição. O limite contaria cada proxy, e não cada visitante.

## Decisão
- **Api e Worker no Render, num serviço web gratuito em Frankfurt,** com a imagem `stockflow-demo`:
  - a imagem reaproveita as imagens da Api e do Worker, sem compilar de novo (`deploy/demo/Dockerfile`);
  - a Api e o Worker dessa imagem são compilados com ReadyToRun. Com 0,1 CPU, a Api passou de cerca de 30 s para cerca de 20 s até responder. O ReadyToRun soma quase um minuto ao build de cada imagem, então só o deploy o liga, e o `docker compose` de quem clona continua sem ele;
  - a Api sobe primeiro, porque aplica as migrations e carrega os dados fictícios. O Worker só sobe quando ela responde, e com prioridade menor no processador, para a Api atender antes quem acordou o serviço;
  - cada processo tem o próprio limite de heap, 200 MB para a Api e 100 MB para o Worker, para que os dois caibam nos 512 MB;
  - se um processo cair, o container cai junto, e o Render o sobe de novo;
  - a Api lê o visitante do `True-Client-IP` (`ForwardedHeaders:ForwardedForHeaderName`).
- **Painel como site estático do Render,** gerado a partir do repositório quando os checks de um commit da `main` passam:
  - os headers de segurança e o fallback de SPA ficam no `render.yaml`;
  - a configuração `azure` do Angular passa a se chamar `online`.
- **Banco no plano gratuito da MonsterASP.NET,** na Europa, com acesso remoto e `Encrypt=True`. A Api aplica as migrations na partida, como no ADR 0015. O servidor é um SQL Server 2025 com certificado da Let's Encrypt para `*.public.databaseasp.net`, TLS 1.2 e 1.3 e suporte ao TDS 8. Por isso, a connection string dispensa o `TrustServerCertificate=True` que o painel da MonsterASP sugere.
- **RabbitMQ na CloudAMQP e Redis na Upstash, os dois em Frankfurt,** perto da Api.
- **O `render.yaml` (Blueprint) descreve os dois serviços.** Os segredos ficam só no Render (`sync: false`).
- **Deploy:**
  - o workflow `Deploy` publica no GHCR só a imagem da demonstração. As imagens da Api e do Worker ficam na máquina do workflow;
  - depois, chama o deploy hook do Render com a tag do commit. O hook é um segredo de longa duração, guardado no ambiente `demo` do GitHub, que só a `main` usa;
  - o hook só publica outra tag da imagem do serviço: o Render recusa qualquer outra imagem;
  - no fim, o workflow espera a Api responder com a tag no header `X-StockFlow-Version`. O Render mantém a versão anterior no ar até a nova subir, e continua com ela se a nova falhar: um 200 sozinho não prova que o deploy deu certo.
- **Saem:** o Bicep, a trava de custo (`Cost guard`), o job `infra` do CI e a configuração do Static Web Apps. Sem cartão, não há cobrança para vigiar.
- **Ficam do ADR 0015:**
  - o ambiente `Demo`;
  - o CORS que só aceita o painel;
  - o aviso de "acordando" no painel;
  - a leitura do IP atrás do proxy.

## Consequências
- **Fica mais fácil:**
  - nenhum serviço tem cartão cadastrado, então nenhum consegue cobrar;
  - não existe trava de custo para manter funcionando;
  - a consulta do outbox e dos jobs a cada 2 s deixa de ser um problema. Os ADRs 0007 e 0011 deixavam esse problema para a S6-02, porque ela gastaria a cota mensal do Azure SQL gratuito. O painel da MonsterASP mostra o uso de CPU do banco, mas sem cota, e o Worker só consulta enquanto o serviço do Render está acordado.
- **Fica mais difícil:**
  - **acordar demora.** Depois de 15 minutos sem visitas, a primeira visita espera o Render ligar o serviço e a Api subir. Num teste local com os limites do plano (0,1 CPU e 512 MB):
    - a Api respondeu em cerca de 20 s com o banco já carregado;
    - na primeira partida, com as migrations e os dados fictícios, levou 76 s, antes do ReadyToRun;
    - os dois processos juntos usaram cerca de 220 MB;
    - no Render, um serviço de teste com uma imagem mínima religou em cerca de 12 s. Uma página aberta no navegador recebeu na hora a página de espera do Render, com status 503 e `Retry-After: 5`. Já o preflight do CORS, que o painel manda antes de cada chamada, esperou o serviço religar (13 s) e recebeu a resposta dele. O aviso de "acordando" do painel cobre essa espera;
  - **os endereços só existem depois da criação.** O painel e a Api ficam em endereços `onrender.com` diferentes, e o de cada um entra à mão na configuração do outro, uma vez;
  - **o banco não tem backup,** e a MonsterASP pode apagar uma conta gratuita parada. Num banco vazio, a Api recria os dados fictícios;
  - **errar a senha do banco** várias vezes bloqueia por 24 horas o IP de quem tenta, e a Api fica sem banco até lá;
  - **o Render precisa ler o repositório** para gerar o painel. O app do Render no GitHub fica autorizado só no repositório `stockflow`;
  - como no ADR 0015, os usuários de teste continuam públicos, e os dados fictícios envelhecem.
- **Revisitar se:**
  - um dos serviços passar a pedir cartão ou acabar com o plano gratuito. Nesse caso, troca-se de serviço, não se paga;
  - o Render deixar de mandar o `True-Client-IP`. Sem ele, todo visitante teria o endereço do proxy, e o limite de 10 tentativas de login por minuto travaria o login de todos;
  - a demonstração tiver visitas suficientes para gastar as 750 horas por mês ou a banda do Render.
