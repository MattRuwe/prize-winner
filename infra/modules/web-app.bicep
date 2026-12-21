// The web app: the Blazor Server UI image, behind external HTTPS ingress on port 8080.
//
// The image is set by the deploy workflow on every push to main (`az containerapp update --image`).
// This module sets it only when the app is first created, or when tools/azure-bootstrap.sh passes
// the image that is already running, so re-deploying the infrastructure never rolls the code back.

param name string
param location string
param environmentId string
param defaultDomain string
param identityId string
param identityClientId string
param registryServer string

@description('Full image reference. The bootstrap passes the running image; the first deploy uses a public placeholder until the workflow pushes a real one.')
param image string

param env array

@description('1 keeps the app warm. 0 lets it sleep when idle: a cold start (migrations included) takes ~30 s, and a webhook sender that gives up after ~15 s loses whatever arrives meanwhile.')
param minReplicas int = 1

@description('More than 1 needs the data protection key ring in blob storage (configured) and sticky sessions (set below), because Blazor Server holds each user\'s circuit on one replica.')
param maxReplicas int = 1

@description('IPv4 ranges (CIDR) allowed to reach the app. Empty lets anyone in. Behind a proxy such as Cloudflare, list only the proxy\'s ranges: anything that trusts a visitor-address header the proxy sets would otherwise trust one a direct caller made up.')
param allowedIpRanges array = []

@description('Custom domains and the managed certificates bound to them: [{ name, certificateId }]. Every one must be listed: a redeploy without them removes them from the app.')
param customDomains array = []

@description('The address people use, for the links the app builds (App__BaseUrl). Empty means the app\'s own Azure address.')
param publicUrl string = ''

param cpu string = '0.5'
param memory string = '1Gi'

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
      ingress: {
        external: true
        targetPort: 8080
        transport: 'http'
        allowInsecure: false
        // Blazor Server: a circuit lives on one replica, so a user must keep reaching it.
        stickySessions: { affinity: 'sticky' }
        customDomains: [for d in customDomains: {
          name: d.name
          certificateId: d.certificateId
          bindingType: 'SniEnabled'
        }]
        ipSecurityRestrictions: [for (range, i) in allowedIpRanges: {
          name: 'allowed-${i}'
          ipAddressRange: range
          action: 'Allow'
        }]
      }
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
          name: 'web'
          image: image
          resources: {
            cpu: json(cpu)
            memory: memory
          }
          env: concat(env, [
            { name: 'AZURE_CLIENT_ID', value: identityClientId }
            { name: 'App__BaseUrl', value: empty(publicUrl) ? 'https://${name}.${defaultDomain}' : publicUrl }
          ])
          probes: [
            {
              // Migrations run before Kestrel listens, so the startup budget is long: 30 x 20 s.
              // A template can't set failureThreshold above 30.
              type: 'Startup'
              tcpSocket: { port: 8080 }
              periodSeconds: 20
              failureThreshold: 30
            }
            {
              // Includes the database check: a replica that can't reach SQL takes no traffic.
              type: 'Readiness'
              httpGet: { path: '/health/ready', port: 8080 }
              periodSeconds: 10
              failureThreshold: 6
            }
            {
              type: 'Liveness'
              httpGet: { path: '/health/live', port: 8080 }
              periodSeconds: 15
              failureThreshold: 3
            }
          ]
        }
      ]
      scale: {
        minReplicas: minReplicas
        maxReplicas: maxReplicas
        rules: [
          {
            name: 'http'
            http: { metadata: { concurrentRequests: '50' } }
          }
        ]
      }
    }
  }
}

output name string = app.name
output fqdn string = app.properties.configuration.ingress.fqdn
