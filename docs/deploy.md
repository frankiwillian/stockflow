# Demonstração pública no Azure

Como publicar a demonstração do StockFlow sem pagar nada. As escolhas estão no [ADR 0015](adr/0015-demonstracao-publica-no-azure.md), e os limites de cada plano no [ADR 0003](adr/0003-dependencias-licencas-projeto-gratuito.md).

Você faz isto uma vez. Depois, cada merge na `main` publica uma versão nova sozinho (workflow `Deploy`).

## O que fica onde

| Peça | Serviço | Quando a cota do mês acaba |
|---|---|---|
| Painel | Azure Static Web Apps (Free) | O plano não tem excedente |
| Api e Worker, no mesmo app | Azure Container Apps (consumo) | **Cobraria.** O workflow `Cost guard` desliga o app em 80 das cerca de 100 horas gratuitas ou em 1,6 dos 2 milhões de requisições, e o religa no mês seguinte |
| Banco | Azure SQL Database (oferta gratuita) | Pausa até o mês seguinte, e a Api não sobe até lá. Com 0,5 vCore, são cerca de 55 horas acordado: costuma acabar antes do app |
| RabbitMQ | CloudAMQP (Little Lemur) | Sem cartão, não há como cobrar |
| Redis | Upstash (Free) | Sem cartão, não há como cobrar. **Não cadastre cartão:** a conta passa para o plano pago |
| Imagens | GitHub Container Registry, públicas | Grátis |

Sem ninguém usando, o app dorme depois de 5 minutos e o banco depois de 15. A primeira visita depois disso leva até um minuto, e o painel avisa.

## 1. Contas e serviços de fora do Azure

1. **CloudAMQP:** crie uma instância **Little Lemur** e copie a URL `amqps://...` da página da instância.
2. **Upstash:** crie um banco Redis no plano **Free** e anote o endpoint e a senha. A connection string fica assim:

   ```
   <endpoint>:6379,password=<senha>,ssl=True,abortConnect=False
   ```

3. **Azure:** crie a conta gratuita. Ela pede um cartão para confirmar a identidade e dura 30 dias, ou até acabar o crédito. Para continuar com a oferta gratuita do SQL e a cota do Container Apps depois disso, é preciso passar para **pagamento por uso**. A partir daí não existe limite de gastos, e o cartão pode ser cobrado. **É o `Cost guard` que impede a cobrança:** confira que ele roda (passo 6) antes de divulgar o link. Instale o [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli).

## 2. Imagens públicas no GitHub

O workflow `Deploy` publica as imagens `stockflow-api` e `stockflow-worker` no GHCR a cada merge na `main`, mesmo antes do Azure existir. Na primeira vez, elas nascem privadas, e o Azure não consegue baixá-las:

1. Abra **Packages** no seu perfil do GitHub.
2. Em cada um dos dois pacotes, vá em **Package settings** → **Change visibility** → **Public**.

## 3. Infraestrutura (Bicep)

No PowerShell, na raiz do repositório:

```powershell
az login
```

```powershell
az group create --name stockflow-demo --location brazilsouth
```

Gere a chave dos tokens e guarde-a só no gerenciador de senhas:

```powershell
[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
```

Aplique o modelo. O nome do SQL Server precisa ser único em todo o Azure. As senhas, a URL do CloudAMQP, a connection string da Upstash e a chave **não** vão no comando: o Azure CLI pede cada uma, sem mostrar o que você digita.

```powershell
az deployment group create --resource-group stockflow-demo --template-file infra/main.bicep --parameters sqlServerName=stockflow-<algo-seu> alertEmail=<seu-email> budgetStartDate=2027-01-01
```

Use em `budgetStartDate` o primeiro dia de um mês que ainda não terminou. No fim, a saída mostra `apiUrl` e `panelUrl`.

## 4. Acesso do GitHub ao Azure, sem segredo (OIDC)

O GitHub prova quem é a cada execução, e o Azure confia só nos workflows do ambiente `demo` deste repositório.

```powershell
$appId = az ad app create --display-name stockflow-deploy --query appId -o tsv
```

```powershell
az ad sp create --id $appId
```

```powershell
az role assignment create --assignee $appId --role Contributor --scope (az group show --name stockflow-demo --query id -o tsv)
```

O papel `Contributor` vale só para este grupo de recursos. Os workflows usam bem menos: atualizar o Container App, ler o token do Static Web App e ler as métricas.

Salve isto como `credential.json`, fora do repositório:

```json
{
  "name": "github-demo",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:frankiwillian/stockflow:environment:demo",
  "audiences": ["api://AzureADTokenExchange"]
}
```

```powershell
az ad app federated-credential create --id $appId --parameters credential.json
```

## 5. Variáveis do GitHub

São variáveis, não segredos: nenhuma delas dá acesso a nada sozinha.

```powershell
gh api --method PUT repos/frankiwillian/stockflow/environments/demo -F "deployment_branch_policy[protected_branches]=false" -F "deployment_branch_policy[custom_branch_policies]=true"
```

Só a `main` pode usar o ambiente `demo`, e com ele o acesso ao Azure:

```powershell
gh api --method POST repos/frankiwillian/stockflow/environments/demo/deployment-branch-policies -f name=main
```

```powershell
gh variable set AZURE_CLIENT_ID --body $appId
```

```powershell
gh variable set AZURE_TENANT_ID --body (az account show --query tenantId -o tsv)
```

```powershell
gh variable set AZURE_SUBSCRIPTION_ID --body (az account show --query id -o tsv)
```

Se o grupo de recursos tiver outro nome, crie também `AZURE_RESOURCE_GROUP`.

## 6. Primeiro deploy

```powershell
gh workflow run Deploy
```

O resumo da execução mostra os endereços do painel e da Api. Depois, rode o `Cost guard` uma vez à mão para conferir que ele lê o consumo:

```powershell
gh workflow run "Cost guard"
```

## Dia a dia

- **Logs:**

  ```powershell
  az containerapp logs show --resource-group stockflow-demo --name stockflow --container api --follow
  ```

- **Horas acordadas e requisições no mês:** o resumo de cada execução do `Cost guard`.
- **Com o app desligado pela trava,** o `Deploy` só publica as imagens e avisa que não mexeu no Azure.
- **Depois do desligamento:** o `Cost guard` religa o app sozinho na primeira hora do mês seguinte.
- **Workflows agendados:** o GitHub desliga o `Cost guard` depois de 60 dias sem atividade no repositório. Confira em **Actions** se ele continua ligado.
- **Apagar tudo:**

  ```powershell
  az group delete --name stockflow-demo
  ```
