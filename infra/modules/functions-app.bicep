// The background-job host: the Azure Functions isolated-worker image, run as a plain container app
// with one always-on replica (timers and queue triggers need a running host). No ingress.
//
// Deployed AFTER the web app by the workflow: web startup applies migrations, so a background job
// never runs against a schema it's ahead of. Image handling is the same as web-app.bicep.

param name string
param location string
param environmentId string
param identityId string
param identityClientId string
param registryServer string
param image string
param env array
param storageAccountName string
param queueServiceUri string

@description('Production, or Staging in an ephemeral environment (whose appsettings.Staging.json keeps every outside provider on its fake).')
param hostEnvironment string = 'Production'

@description('Names of the queue-trigger connections the Functions code binds to (Connection = "..."). Each becomes identity-based: <name>__queueServiceUri, __credential, __clientId.')
param queueConnections array = []

var hostStorage = [
  // Identity-based host storage (leases, timer schedule state). The identity needs Storage Blob
  // Data Owner, not Contributor (storage.bicep's dataOwnerPrincipalIds).
  { name: 'AzureWebJobsStorage__accountName', value: storageAccountName }
  { name: 'AzureWebJobsStorage__credential', value: 'managedidentity' }
  { name: 'AzureWebJobsStorage__clientId', value: identityClientId }
]
var triggerUris = [for c in queueConnections: { name: '${c}__queueServiceUri', value: queueServiceUri }]
var triggerCredentials = [for c in queueConnections: { name: '${c}__credential', value: 'managedidentity' }]
var triggerClientIds = [for c in queueConnections: { name: '${c}__clientId', value: identityClientId }]

resource app 'Microsoft.App/containerApps@2025-01-01' = {
  name: name
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${identityId}': {} }
  }
  properties: {
    managedEnvironmentId: environmentId
    configuration: {
      activeRevisionsMode: 'Single'
      registries: [
        {
          server: registryServer
          identity: identityId
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'functions'
          image: image
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: concat(env, hostStorage, triggerUris, triggerCredentials, triggerClientIds, [
            { name: 'AZURE_CLIENT_ID', value: identityClientId }
            { name: 'AZURE_FUNCTIONS_ENVIRONMENT', value: hostEnvironment }
            { name: 'DOTNET_ENVIRONMENT', value: hostEnvironment }
          ])
        }
      ]
      scale: {
        minReplicas: 1
        maxReplicas: 1
      }
    }
  }
}

output name string = app.name
