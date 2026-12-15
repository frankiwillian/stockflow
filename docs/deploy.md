# Demonstração pública no Render

Como publicar a demonstração do StockFlow sem pagar nada e sem cartão em nenhum serviço. As escolhas estão no [ADR 0016](adr/0016-demonstracao-publica-no-render-e-na-monsterasp.md), e os limites de cada plano no [ADR 0003](adr/0003-dependencias-licencas-projeto-gratuito.md).

Você faz isto uma vez. Depois, cada merge na `main` publica uma versão nova sozinho: o workflow `Deploy` atualiza a Api e o Worker, e o Render gera o painel.

## O que fica onde

| Peça | Serviço | Quando um limite gratuito acaba |
|---|---|---|
| Painel | Render, site estático | O Render suspende os serviços gratuitos até o mês seguinte |
| Api e Worker, no mesmo container | Render, serviço web Free (0,1 CPU e 512 MB), em Frankfurt | Igual: suspensão até o mês seguinte |
| Banco | MonsterASP.NET, plano Free (SQL Server, 1 GB), na Europa | O banco não passa de 1 GB |
| RabbitMQ | CloudAMQP, Little Lemur, em Frankfurt | Sem cartão, não há como cobrar |
| Redis | Upstash, Free, em Frankfurt | Sem cartão, não há como cobrar |
| Imagens | GitHub Container Registry, públicas | Grátis |

**Não cadastre cartão em nenhum deles.** Sem cartão, passar de um limite trava o serviço. Com cartão, o Render cobra o excedente, e a conta da Upstash passa para o plano pago.

Sem ninguém usando, o Render desliga a Api depois de 15 minutos. A primeira visita depois disso espera ele religar o serviço e a Api subir, e o painel avisa enquanto isso.

## 1. Banco na MonsterASP

1. Crie a conta no plano **Free** da [MonsterASP.NET](https://www.monsterasp.net/ASP.NET-Freehosting/). Ela não pede cartão.
2. Em **Databases**, crie um banco MSSQL. Guarde a senha só no gerenciador de senhas.
3. No banco, abra **Users** → **Remote access** e mude para **Enabled**. Anote o servidor, que tem `public` no nome (`dbXXXX.public.databaseasp.net`).
4. A connection string fica assim:

   ```
   Server=<servidor>;Database=<banco>;User Id=<usuário>;Password=<senha>;Encrypt=True
   ```

   O certificado do servidor é válido, então não use `TrustServerCertificate`. **Confira a senha antes de usar:** várias tentativas erradas bloqueiam o IP de quem tenta por 24 horas, e a Api fica sem banco até lá.

A Api cria as tabelas e carrega os dados fictícios na primeira partida.

## 2. RabbitMQ e Redis

1. **CloudAMQP:** crie uma instância **Little Lemur** na região **AWS EU-Central-1 (Frankfurt)** e copie a URL `amqps://...` da página da instância.
2. **Upstash:** crie um banco Redis no plano **Free**, na região **Frankfurt (eu-central-1)**, e anote o endpoint e a senha. A connection string fica assim:

   ```
   <endpoint>:6379,password=<senha>,ssl=True,abortConnect=False
   ```

## 3. Chave dos tokens

Este comando gera a chave e a copia para a área de transferência, sem mostrar na tela. Guarde-a só no gerenciador de senhas:

```powershell
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b) | Set-Clipboard
```

## 4. Imagem pública no GitHub

Depois do merge deste deploy na `main`, o workflow `Deploy` publica no GHCR as imagens `stockflow-api`, `stockflow-worker` e `stockflow-demo`. Elas nascem privadas, e o Render só baixa a `stockflow-demo` se ela for pública:

1. Abra **Packages** no seu perfil do GitHub.
2. No pacote `stockflow-demo`, vá em **Package settings** → **Change visibility** → **Public**.

## 5. Serviços no Render

1. Entre no [Render](https://render.com) com o GitHub. Ele não pede cartão.
2. Clique em **New** → **Blueprint** e conecte o GitHub. Quando o GitHub perguntar, escolha **Only select repositories** e marque só o `stockflow`. O Render precisa ler o repositório para gerar o painel.
3. Escolha o repositório. O Render lê o `render.yaml` e mostra dois serviços gratuitos: `stockflow-demo-api` e `stockflow-panel`.
4. Preencha os valores que ele pede:

   | Serviço | Variável | Valor |
   |---|---|---|
   | `stockflow-demo-api` | `ConnectionStrings__SqlServer` | A do passo 1 |
   | `stockflow-demo-api` | `ConnectionStrings__RabbitMQ` | A URL `amqps://` do passo 2 |
   | `stockflow-demo-api` | `ConnectionStrings__Redis` | A do passo 2 |
   | `stockflow-demo-api` | `Jwt__Key` | A do passo 3 |
   | `stockflow-demo-api` | `Cors__AllowedOrigins__0` | `https://stockflow-panel.onrender.com` |
   | `stockflow-panel` | `API_URL` | `https://stockflow-demo-api.onrender.com` |

5. Confirme. O Render baixa a imagem, gera o painel e sobe os dois.
6. Confira o endereço no topo da página de cada serviço. Se o nome já era de outra pessoa, o Render acrescenta um sufixo. Nesse caso, corrija a variável do outro serviço em **Environment** e publique de novo em **Manual Deploy**.
7. Abra `https://stockflow-demo-api.onrender.com/health/ready`. Com o banco, o RabbitMQ e o Redis certos, a resposta é `Healthy`. Depois, abra o painel e entre com um usuário de teste.

## 6. Deploy automático

1. No serviço `stockflow-demo-api`, abra **Settings** → **Deploy Hook** e copie o endereço. Ele é um segredo: com ele, qualquer um publica outra versão da imagem.
2. Crie o ambiente `demo` no GitHub. Só a `main` pode usá-lo, e com ele o deploy hook:

   ```powershell
   gh api --method PUT repos/frankiwillian/stockflow/environments/demo -F "deployment_branch_policy[protected_branches]=false" -F "deployment_branch_policy[custom_branch_policies]=true"
   ```

   ```powershell
   gh api --method POST repos/frankiwillian/stockflow/environments/demo/deployment-branch-policies -f name=main
   ```

3. Guarde o hook como segredo do ambiente. O `gh` pede o valor sem mostrar o que você cola:

   ```powershell
   gh secret set RENDER_DEPLOY_HOOK --env demo
   ```

4. Os endereços, que o workflow confere no fim, são variáveis. Use os endereços reais do passo 5, sem barra no fim:

   ```powershell
   gh variable set DEMO_API_URL --body https://stockflow-demo-api.onrender.com
   ```

   ```powershell
   gh variable set DEMO_PANEL_URL --body https://stockflow-panel.onrender.com
   ```

5. Rode o deploy uma vez à mão:

   ```powershell
   gh workflow run Deploy
   ```

   O resumo da execução mostra os endereços do painel e da Api.

## Dia a dia

- **Logs:** na página do serviço no Render, em **Logs**.
- **Horas do mês:** o plano tem 750 horas por mês. Um serviço ligado o mês inteiro usa no máximo 744. Acompanhe em **Billing**.
- **A primeira visita do dia é lenta:** o serviço religa em cerca de um minuto, e o painel avisa enquanto isso.
- **Banco parado:** a MonsterASP arquiva um banco gratuito depois de 6 meses sem conexão. Para restaurar, abra um chamado no suporte, ou apague o banco e crie outro com o mesmo nome. A Api recria as tabelas e os dados fictícios.
- **Apagar tudo:** apague o Blueprint e os dois serviços no Render, o banco na MonsterASP, a instância na CloudAMQP e o banco na Upstash. No GitHub, apague o ambiente `demo` e as variáveis `DEMO_API_URL` e `DEMO_PANEL_URL`.
