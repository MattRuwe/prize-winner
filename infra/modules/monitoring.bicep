// Log Analytics + workspace-based Application Insights. The Container Apps environment sends every
// container's console and system logs to the workspace (ContainerAppConsoleLogs_CL,
// ContainerAppSystemLogs_CL); the apps send traces, requests and metrics to App Insights, which
// stores them in the same workspace (AppTraces, AppRequests, ...). docs/dev/production-logs.md says
// which table answers which question.

param namePrefix string
param location string

@description('Days of log retention. 30 is included in the Log Analytics price.')
param retentionInDays int = 30

@description('Daily ingestion cap in GB; -1 for none. A cap stops logging for the rest of the day when hit, so size it well above a normal day.')
param dailyQuotaGb string = '-1'

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${namePrefix}-logs'
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: retentionInDays
    workspaceCapping: { dailyQuotaGb: json(dailyQuotaGb) }
  }
}

resource insights 'Microsoft.Insights/components@2020-02-02' = {
  name: '${namePrefix}-insights'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logs.id
  }
}

output workspaceId string = logs.id
output workspaceName string = logs.name
output insightsName string = insights.name
output insightsId string = insights.id
output insightsConnectionString string = insights.properties.ConnectionString
