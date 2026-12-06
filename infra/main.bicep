// The public demonstration on free plans (ADR 0015). Applied once by hand (docs/deploy.md); the deploy workflow only
// changes the images and publishes the panel.
targetScope = 'resourceGroup'

@description('Where the Api, the Worker and the database run.')
param location string = resourceGroup().location

@description('Static Web Apps exists only in some regions.')
@allowed(['eastus2', 'centralus', 'westus2', 'westeurope', 'eastasia'])
param panelLocation string = 'eastus2'

@description('Unique in all of Azure: it becomes <name>.database.windows.net.')
param sqlServerName string

@description('Login of the administrator of the SQL Server. The Api uses it too.')
param sqlAdminLogin string = 'stockflow'

@secure()
@description('Password of the administrator of the SQL Server.')
param sqlAdminPassword string

@secure()
@description('URL of the CloudAMQP instance (amqps://...).')
param rabbitMqUrl string

@secure()
@description('Upstash in the format of StackExchange.Redis: host:6379,password=...,ssl=True,abortConnect=False')
param redisConnectionString string

@secure()
@description('Key that signs the tokens of the Api: at least 32 characters that nobody else knows.')
param jwtKey string

@description('Who receives the alert of the budget.')
param alertEmail string

@description('First day of the month when the budget starts, such as 2027-01-01.')
param budgetStartDate string

@description('The first image of the Api. The deploy workflow changes it on each version.')
param apiImage string = 'ghcr.io/frankiwillian/stockflow-api:latest'

@description('The first image of the Worker. The deploy workflow changes it on each version.')
param workerImage string = 'ghcr.io/frankiwillian/stockflow-worker:latest'

var appName = 'stockflow'
var panelName = 'stockflow-panel'
var databaseName = 'StockFlow'

resource sqlServer 'Microsoft.Sql/servers@2023-08-01' = {
  name: sqlServerName
  location: location
  properties: {
    administratorLogin: sqlAdminLogin
    administratorLoginPassword: sqlAdminPassword
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
  }
}

// Only the services of Azure get in, of any tenant: the Container Apps of the consumption plan have no fixed address.
// The password of the database, which nobody else knows, is what protects it (ADR 0015).
resource sqlFirewall 'Microsoft.Sql/servers/firewallRules@2023-08-01' = {
  parent: sqlServer
  name: 'AllowAzureServices'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

// The free offer: 100,000 vCore-seconds a month. When they end, the database pauses until the next month and
// charges nothing (AutoPause). The other option, BillOverUsage, charges and cannot be turned back.
resource database 'Microsoft.Sql/servers/databases@2023-08-01' = {
  parent: sqlServer
  name: databaseName
  location: location
  sku: {
    name: 'GP_S_Gen5'
    tier: 'GeneralPurpose'
    family: 'Gen5'
    capacity: 2
  }
  properties: {
    useFreeLimit: true
    freeLimitExhaustionBehavior: 'AutoPause'
    // The shortest: each visit keeps the database awake this long after the app sleeps.
    autoPauseDelay: 15
    minCapacity: json('0.5')
    maxSizeBytes: 34359738368
    requestedBackupStorageRedundancy: 'Local'
  }
}

// No Log Analytics: it charges above 5 GB a month. The logs are read with `az containerapp logs show`.
resource environment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${appName}-env'
  location: location
  properties: {}
}

resource panel 'Microsoft.Web/staticSites@2023-12-01' = {
  name: panelName
  location: panelLocation
  sku: {
    name: 'Free'
    tier: 'Free'
  }
  properties: {}
}

var sqlConnectionString = 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Database=${databaseName};User Id=${sqlAdminLogin};Password=${sqlAdminPassword};Encrypt=True;Connect Timeout=60'

var sharedEnvironment = [
  { name: 'ASPNETCORE_ENVIRONMENT', value: 'Demo' }
  { name: 'DOTNET_ENVIRONMENT', value: 'Demo' }
  { name: 'ConnectionStrings__SqlServer', secretRef: 'sql' }
  { name: 'ConnectionStrings__RabbitMQ', secretRef: 'rabbitmq' }
  { name: 'ConnectionStrings__Redis', secretRef: 'redis' }
  { name: 'Jwt__Key', secretRef: 'jwt' }
]

// The Api and the Worker in the same app: they wake up and sleep together, so the Worker never keeps the database
// awake alone. 0.25 vCPU and 0.5 GiB each: the free quota gives about 100 hours awake a month.
resource app 'Microsoft.App/containerApps@2024-03-01' = {
  name: appName
  location: location
  properties: {
    managedEnvironmentId: environment.id
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        transport: 'auto'
        allowInsecure: false
      }
      secrets: [
        { name: 'sql', value: sqlConnectionString }
        { name: 'rabbitmq', value: rabbitMqUrl }
        { name: 'redis', value: redisConnectionString }
        { name: 'jwt', value: jwtKey }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: apiImage
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: concat(sharedEnvironment, [
            // The login limit counts each visitor, not the proxy of Azure.
            { name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED', value: 'true' }
            { name: 'Cors__AllowedOrigins__0', value: 'https://${panel.properties.defaultHostname}' }
          ])
          probes: [
            // Live only answers after the migrations and the demonstration data: the first start can take a while,
            // and the database may be waking up too.
            // Up to about 3 minutes: the failureThreshold of Container Apps goes up to 10.
            {
              type: 'Startup'
              httpGet: { path: '/health/live', port: 8080 }
              initialDelaySeconds: 10
              periodSeconds: 15
              failureThreshold: 10
            }
            // Live and not ready: a broker that is down must not take the whole demonstration off the air.
            {
              type: 'Readiness'
              httpGet: { path: '/health/live', port: 8080 }
              periodSeconds: 10
            }
            {
              type: 'Liveness'
              httpGet: { path: '/health/live', port: 8080 }
              periodSeconds: 30
            }
          ]
        }
        {
          name: 'worker'
          image: workerImage
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: sharedEnvironment
        }
      ]
      scale: {
        // Zero when nobody uses it for 5 minutes. One at most: the quota, and the jobs of the Worker, count on it.
        minReplicas: 0
        maxReplicas: 1
        rules: [
          {
            name: 'http'
            http: {
              metadata: {
                concurrentRequests: '20'
              }
            }
          }
        ]
      }
    }
  }
}

// Only a warning: the cost guard workflow is what turns the demonstration off (docs/deploy.md).
resource budget 'Microsoft.Consumption/budgets@2023-11-01' = {
  name: 'stockflow-zero'
  properties: {
    category: 'Cost'
    amount: 1
    timeGrain: 'Monthly'
    timePeriod: {
      startDate: budgetStartDate
    }
    notifications: {
      anyCost: {
        enabled: true
        operator: 'GreaterThan'
        // A percentage of the amount: 1% of 1, so any cost at all.
        threshold: 1
        thresholdType: 'Actual'
        contactEmails: [alertEmail]
      }
    }
  }
}

output apiUrl string = 'https://${app.properties.configuration.ingress.fqdn}'
output panelUrl string = 'https://${panel.properties.defaultHostname}'
output appName string = app.name
output panelName string = panel.name
