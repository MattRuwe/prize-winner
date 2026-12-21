// Production infrastructure for Template App, in one resource group.
//
//   monitoring          Log Analytics + Application Insights
//   identities          one user-assigned managed identity per app, so their roles exist before the
//                       apps do (a system-assigned identity is born with the app, too late for its
//                       first image pull)
//   registry            Azure Container Registry; the apps pull with AcrPull
//   sql                 Azure SQL, Entra-only auth; an Entra group is the administrator
//   storage             blobs (data protection key ring, app files) and queues; no shared keys
//   keyvault            the app's own third-party secrets
//   containerapps env   with its logs in the workspace
//   web app             Blazor Server, external ingress
//   functions app       background jobs [functions option]
//
// Deployed by tools/azure-bootstrap.sh, never by hand and never by the deploy workflow. The workflow
// only updates the apps' images. The bootstrap passes the images that are running, so re-deploying
// this file never rolls the code back; it can be re-run safely whenever this file changes.

targetScope = 'resourceGroup'

@description('Lowercase prefix for every resource name (AZURE_NAME_PREFIX in tools/project.conf; <prefix>-<name> for an ephemeral environment). At most 27, so <prefix>-func fits Container Apps\' 32. Globally unique names (registry, storage, vault) end in a hash of the resource group, so they never collide.')
@minLength(3)
@maxLength(27)
param namePrefix string

param location string = resourceGroup().location

@allowed(['production', 'ephemeral'])
@description('production (tools/azure-bootstrap.sh), or a short-lived test environment (tools/env.sh, the ephemeral option): no purge protection, a log cap, and a web app that sleeps.')
param environmentKind string = 'production'

@description('The web app\'s name (AZURE_WEB_APP).')
param webAppName string = '${namePrefix}-web'

@description('The database name (AZURE_SQL_DATABASE).')
param databaseName string

@description('Display name and object id of the Entra group that administers Azure SQL (AZURE_SQL_ADMIN_GROUP).')
param sqlAdminGroupName string
param sqlAdminGroupObjectId string

param sqlSkuName string = 'Basic'
param sqlSkuTier string = 'Basic'

@description('Object id of the maintainer: Key Vault Secrets Officer on the vault.')
param maintainerObjectId string = ''

@description('Object id of the deploy workflow\'s service principal: Contributor on this group (to update the apps) and AcrPush. Empty skips both.')
param deployerPrincipalId string = ''

@description('False on the bootstrap\'s first pass: everything but the apps, so the registry exists to build the first images into.')
param deployApps bool = true

@description('The web image to run. The bootstrap passes the running one, or the one it just built.')
param webImage string = ''

param webMinReplicas int = environmentKind == 'production' ? 1 : 0
param webMaxReplicas int = 1

@description('IPv4 ranges (CIDR) allowed to reach the web app. Empty lets anyone in. To admit only Cloudflare, list its ranges from https://www.cloudflare.com/ips-v4 and set PRODUCTION_URL in tools/project.conf, so the deploy smoke test goes through Cloudflare too.')
param webAllowedIpRanges array = []

@description('The address people use (https://www.example.com), for the links the app builds. Empty means the web app\'s Azure address.')
param webPublicUrl string = ''

@description('The web app\'s custom domains, each with the name of the managed certificate Azure issued for it: [{ name, certificate }]. They must be listed here: a redeploy without them removes them from the app (infra/SETUP.md: Changing the Infrastructure).')
param webCustomDomains array = []

@description('More web app settings, for an ephemeral environment (ASPNETCORE_ENVIRONMENT=Staging, its seed admin, its banner).')
param webExtraSettings array = []

@description('Blob containers. data-protection-keys is required by the web app.')
param blobContainers array = ['data-protection-keys']

@description('Queues the apps use.')
param queues array = []

// [opt:functions]
@description('The Functions app\'s name (AZURE_FUNCTIONS_APP).')
param functionsAppName string = '${namePrefix}-func'

@description('The Functions image to run; same rule as webImage.')
param functionsImage string = ''

@description('The queue-trigger connection names the Functions code binds to (QueueTrigger Connection = "..."); each is made identity-based. Add a queue\'s name to `queues` too.')
param functionsQueueConnections array = ['WorkItemsStorage']
// [/opt:functions]

var compactPrefix = replace(namePrefix, '-', '')
var suffix = uniqueString(resourceGroup().id)

// ── Monitoring ────────────────────────────────────────────────────────────────────────────────────

module monitoring 'modules/monitoring.bicep' = {
  name: 'monitoring'
  params: {
    namePrefix: namePrefix
    location: location
    // An ephemeral environment caps its logs at 0.2 GB a day; production has no cap.
    dailyQuotaGb: environmentKind == 'production' ? '-1' : '0.2'
  }
}

// ── Identities ────────────────────────────────────────────────────────────────────────────────────

resource webIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${namePrefix}-web-id'
  location: location
}

// [opt:functions]
resource funcIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${namePrefix}-func-id'
  location: location
}
// [/opt:functions]

var appPrincipalIds = [
  webIdentity.properties.principalId
  // [opt:functions]
  funcIdentity.properties.principalId
  // [/opt:functions]
]

// ── Registry, SQL, storage, vault ─────────────────────────────────────────────────────────────────

module registry 'modules/registry.bicep' = {
  name: 'registry'
  params: {
    name: '${take(compactPrefix, 37)}${suffix}'
    location: location
    pullPrincipalIds: appPrincipalIds
    pushPrincipalIds: empty(deployerPrincipalId) ? [] : [deployerPrincipalId]
  }
}

module sql 'modules/sql.bicep' = {
  name: 'sql'
  params: {
    serverName: '${namePrefix}-sql-${suffix}'
    databaseName: databaseName
    location: location
    adminGroupName: sqlAdminGroupName
    adminGroupObjectId: sqlAdminGroupObjectId
    skuName: sqlSkuName
    skuTier: sqlSkuTier
  }
}

module storage 'modules/storage.bicep' = {
  name: 'storage'
  params: {
    name: '${take(compactPrefix, 11)}${suffix}'
    location: location
    containers: concat(blobContainers, [
      // [opt:functions]
      'azure-webjobs-hosts'
      'azure-webjobs-secrets'
      // [/opt:functions]
    ])
    queues: queues
    dataContributorPrincipalIds: [webIdentity.properties.principalId]
    dataOwnerPrincipalIds: [
      // [opt:functions]
      funcIdentity.properties.principalId
      // [/opt:functions]
    ]
  }
}

module keyVault 'modules/keyvault.bicep' = {
  name: 'keyvault'
  params: {
    name: '${take(compactPrefix, 9)}kv${suffix}'
    location: location
    readerPrincipalIds: appPrincipalIds
    maintainerObjectId: maintainerObjectId
    production: environmentKind == 'production'
    officerPrincipalIds: environmentKind == 'ephemeral' && !empty(deployerPrincipalId) ? [deployerPrincipalId] : []
  }
}

// The deploy workflow updates the apps' images and reads their revisions.
var contributor = 'b24988ac-6180-42a0-ab88-20f7382dd24c'
resource deployerContributor 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(deployerPrincipalId)) {
  name: guid(resourceGroup().id, deployerPrincipalId, contributor)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', contributor)
    principalId: deployerPrincipalId
    principalType: 'ServicePrincipal'
  }
}

// ── Apps ──────────────────────────────────────────────────────────────────────────────────────────

module containerAppsEnvironment 'modules/container-apps-environment.bicep' = {
  name: 'container-apps-environment'
  params: {
    name: '${namePrefix}-cae'
    location: location
    workspaceName: monitoring.outputs.workspaceName
  }
}

// What both apps read. Connection names match the AppHost's resource names (DefaultConnection,
// blobs, queues), so the same code reads its connections locally and in Azure.
var sharedSettings = [
  { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: monitoring.outputs.insightsConnectionString }
  { name: 'KeyVault__VaultUri', value: keyVault.outputs.uri }
  { name: 'ConnectionStrings__blobs', value: storage.outputs.blobEndpoint }
  { name: 'ConnectionStrings__queues', value: storage.outputs.queueEndpoint }
  // Every SQL statement at Information is most of the console log, and ingestion is billed by the GB.
  { name: 'Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command', value: 'Warning' }
]

// No password: the managed identity signs in, and the Entra admin group gives it its rights.
func sqlConnection(serverFqdn string, database string, clientId string) string =>
  'Server=tcp:${serverFqdn},1433;Initial Catalog=${database};Authentication=Active Directory Managed Identity;User Id=${clientId};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;'

// Using the registry's outputs makes each app wait for the whole registry module, AcrPull
// assignments included, so the first image pull is authorized.
module web 'modules/web-app.bicep' = if (deployApps) {
  name: 'web-app'
  params: {
    name: webAppName
    location: location
    environmentId: containerAppsEnvironment.outputs.id
    defaultDomain: containerAppsEnvironment.outputs.defaultDomain
    identityId: webIdentity.id
    identityClientId: webIdentity.properties.clientId
    registryServer: registry.outputs.loginServer
    image: webImage
    minReplicas: webMinReplicas
    maxReplicas: webMaxReplicas
    allowedIpRanges: webAllowedIpRanges
    customDomains: [for d in webCustomDomains: {
      name: d.name
      certificateId: resourceId('Microsoft.App/managedEnvironments/managedCertificates', '${namePrefix}-cae', d.certificate)
    }]
    publicUrl: webPublicUrl
    env: concat(sharedSettings, [
      { name: 'ConnectionStrings__DefaultConnection', value: sqlConnection(sql.outputs.serverFqdn, sql.outputs.databaseName, webIdentity.properties.clientId) }
      { name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED', value: 'true' }
      { name: 'DataProtection__BlobContainerUri', value: '${storage.outputs.blobEndpoint}data-protection-keys' }
    ], webExtraSettings)
  }
}

// [opt:functions]
module functions 'modules/functions-app.bicep' = if (deployApps) {
  name: 'functions-app'
  // After the web app: its startup applies the migrations the jobs query against.
  dependsOn: [web]
  params: {
    name: functionsAppName
    location: location
    environmentId: containerAppsEnvironment.outputs.id
    identityId: funcIdentity.id
    identityClientId: funcIdentity.properties.clientId
    registryServer: registry.outputs.loginServer
    image: functionsImage
    storageAccountName: storage.outputs.name
    queueServiceUri: storage.outputs.queueEndpoint
    queueConnections: functionsQueueConnections
    hostEnvironment: environmentKind == 'production' ? 'Production' : 'Staging'
    env: concat(sharedSettings, [
      { name: 'ConnectionStrings__DefaultConnection', value: sqlConnection(sql.outputs.serverFqdn, sql.outputs.databaseName, funcIdentity.properties.clientId) }
    ])
  }
}
// [/opt:functions]

// ── For the bootstrap and the workflow ────────────────────────────────────────────────────────────

output registryName string = registry.outputs.name
output registryLoginServer string = registry.outputs.loginServer
output sqlServerName string = sql.outputs.serverName
output sqlServerFqdn string = sql.outputs.serverFqdn
output storageAccountName string = storage.outputs.name
output keyVaultName string = keyVault.outputs.name
output insightsName string = monitoring.outputs.insightsName
output workspaceName string = monitoring.outputs.workspaceName
output webIdentityPrincipalId string = webIdentity.properties.principalId
output webFqdn string = deployApps ? web!.outputs.fqdn : ''
output keyVaultUri string = keyVault.outputs.uri
// [opt:functions]
output funcIdentityPrincipalId string = funcIdentity.properties.principalId
// [/opt:functions]
