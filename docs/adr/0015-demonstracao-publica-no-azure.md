# 0015. Demonstração pública no Azure: painel à parte, Api e Worker juntos e trava de custo

- **Status:** Substituído por [0016](0016-demonstracao-publica-no-render-e-na-monsterasp.md). A conta gratuita do Azure foi recusada, e o pagamento por uso quebraria a regra do projeto gratuito
- **Data:** 2026-12-05
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
Quem avalia o projeto deve conseguir abrir uma demonstração na internet, sem instalar nada ([issue 76](https://github.com/frankiwillian/stockflow/issues/76)). O projeto é 100% gratuito ([ADR 0003](0003-dependencias-licencas-projeto-gratuito.md)), então nenhuma peça pode gerar cobrança.

As restrições:

- **Quase tudo para sozinho na cota.** CloudAMQP e Upstash não têm cartão cadastrado. O Azure SQL Database gratuito pausa até o mês seguinte, e o Static Web Apps Free não tem excedente.
- **O Container Apps é a exceção:** acima de 180.000 vCPU-segundos, 360.000 GiB-segundos ou 2 milhões de requisições por mês, ele cobra. Ligado o mês inteiro, só a Api já passaria da cota.
- **A conta gratuita do Azure dura 30 dias.** Depois, as ofertas gratuitas só continuam com pagamento por uso, que não tem limite de gastos.
- **O Worker consulta o outbox e os jobs a cada poucos segundos** ([ADR 0007](0007-outbox-transacional.md) e [ADR 0011](0011-recalculo-noturno-com-hangfire.md)). Sozinho, ele manteria o banco acordado.
- **Fora de Development, a Api não roda as migrations e não cria os usuários de teste.** Abrir o firewall do banco para o runner do GitHub também não é uma boa ideia.
- **Nenhum segredo de longa duração** no GitHub.

## Opções consideradas

### Onde fica o painel
1. **Static Web Apps Free, num domínio próprio**
   - Prós:
     - abre na hora, mesmo com a Api dormindo, e pode avisar que a demonstração está acordando;
     - não gasta a cota do Container Apps.
   - Contras: a Api precisa de CORS, a CSP do painel precisa liberar o domínio da Api, e o endereço da Api entra no build.
2. **O nginx da imagem como mais um container do mesmo app**
   - Prós: mesmo domínio, sem CORS e sem mudança no painel.
   - Contras:
     - a primeira página fica em branco durante a partida a frio, sem nenhum aviso;
     - um terceiro container gasta a cota mais depressa: cerca de 66 horas por mês, em vez de 100.

### Onde fica o Worker
1. **Segundo container do mesmo Container App da Api**
   - Prós: os dois acordam com a primeira requisição e dormem juntos, e o banco pausa logo depois.
   - Contras:
     - os jobs e o outbox só andam com alguém usando;
     - o recálculo das 2h roda quando a demonstração acordar. O Hangfire executa uma vez o que perdeu.
2. **Um app próprio, sempre ligado**
   - Contras: gasta a cota inteira e mantém o banco acordado.
3. **Um job agendado do Container Apps**
   - Contras: o Worker teria de virar um processo que termina, e o outbox ficaria parado entre as execuções.

### Migrations e usuários de teste
1. **Um ambiente `Demo`, que faz na partida o que Development faz:** migrations, usuários de teste, dados de demonstração e Swagger. Fora isso, se comporta como produção: chave de token obrigatória, log em JSON e detalhe do `/health/ready` escondido.
2. **Migrations como passo do deploy**
   - Contras: o firewall do banco teria de aceitar o runner do GitHub, e os usuários de teste continuariam faltando.

### Trava de custo
1. **Workflow agendado do GitHub**
   - A cada hora, ele soma as horas acordadas do mês, pela métrica de réplicas, e as requisições.
   - Em 80 horas ou 1,6 milhão de requisições (80% da cota), desliga o ingresso do app. No mês seguinte, religa.
   - O alerta de orçamento do Azure só avisa por e-mail.
2. **Só o alerta de orçamento**
   - Contras: o Azure não para nada sozinho, e a cobrança chega antes de alguém ler o e-mail.
3. **Automation ou Logic App ligados ao orçamento**
   - Contras: mais duas peças, cada uma com o próprio limite gratuito para conferir.

## Decisão
A primeira opção de cada questão:

- **Painel:** Static Web Apps Free.
  - O build `azure` do Angular leva os usuários de teste.
  - O deploy grava o endereço da Api (`scripts/point-to-api.mjs`) e acrescenta esse domínio ao `connect-src` da CSP.
  - O `staticwebapp.config.json` manda `frame-ancestors` e os outros headers.
  - Quando uma chamada passa de 3 s, o painel avisa que a demonstração está acordando, e o login espera até 90 s.
- **Api e Worker** no mesmo Container App, com 0,25 vCPU e 0,5 GiB cada:
  - no máximo 1 réplica, escala até zero e cerca de 100 horas acordado por mês;
  - a Api só aceita o domínio do painel (`Cors:AllowedOrigins`);
  - lê o IP de cada visitante atrás do proxy (`ASPNETCORE_FORWARDEDHEADERS_ENABLED`), para o limite de login.
- **Ambiente `Demo`** na Api e no Worker.
- **Trava de custo** com o workflow `Cost guard`, mais um orçamento de 1 que só avisa.
- **O deploy só aceita a `main` deste repositório:** um PR de fork não dispara a publicação, e o ambiente `demo` do GitHub, o único em que o Azure confia, só aceita a `main`.
- **Banco** com pausa depois de 15 minutos, o mínimo. Ele fica liberado para os serviços do Azure, porque o Container Apps de consumo não tem endereço fixo. A senha, que só o Azure conhece, é o que o protege.
- **Infraestrutura em Bicep** (`infra/main.bicep`), aplicada uma vez pelo Franklin.
  - Os segredos entram como parâmetros seguros e ficam só no Azure.
  - O workflow `Deploy` entra no Azure por OIDC, publica as imagens no GHCR, troca a imagem dos dois containers e publica o painel com um token lido na hora.
- **Sem Log Analytics**, que cobra acima de 5 GB. Os logs ficam no `az containerapp logs show`.

## Consequências
- **Fica mais fácil:** abrir a demonstração com um link, sem conta e sem instalação. Cada merge na `main` publica uma versão nova.
- **Fica mais difícil:**
  - a primeira visita depois de um tempo parado leva até um minuto;
  - os usuários de teste são públicos, então qualquer visitante pode mudar os dados;
  - os dados fictícios envelhecem, porque as vendas param no dia da carga. A recarga fica para outra issue;
  - com a cota gasta, a demonstração fica fora do ar até o mês seguinte. A do banco, cerca de 55 horas acordado, costuma acabar antes da do app. Um robô visitando a demonstração pode gastar as duas em poucos dias, sem gerar cobrança;
  - a trava depende do GitHub Actions: se ela parar de rodar, nada impede a cobrança do Container Apps além do alerta.
- **O GitHub desliga workflows agendados** depois de 60 dias sem atividade no repositório. Sem commits, a trava precisa ser religada em Actions.
- **Revisitar se:**
  - a cota do Container Apps mudar;
  - a demonstração passar a ter visitas suficientes para estourar as 80 horas;
  - um provedor tirar o plano gratuito (trocar de provedor, não pagar).
