// Stops a container app that sends too much data or takes too many requests, because Azure bills both without limit.
// Two alerts call a Logic App, which stops the app. A person starts it again.
//
// Apply it by hand, not with aspire deploy: it creates a role, which the identity that deploys usually may not do.
targetScope = 'resourceGroup'

@description('The container app to stop, in this resource group.')
param appName string

@description('The bytes sent in six hours above which the app is stopped.')
param maxBytesSent int

@description('The requests in six hours above which the app is stopped.')
param maxRequests int

@description('An action group in this resource group that is also told, or empty for none.')
param actionGroupName string

@description('The bytes sent in an hour above which the action group is warned, or 0 for no warning.')
param warnAtBytesSent int

@description('The requests in an hour above which the action group is warned, or 0 for no warning.')
param warnAtRequests int

param location string = resourceGroup().location

var name = '${appName}-shut-off'
var told = empty(actionGroupName) ? [] : [ resourceId('Microsoft.Insights/actionGroups', actionGroupName) ]

// A longer window bounds a slow flood more tightly, but an alert that fired does not fire again until the flood has
// left the window, so it also leaves an app that was started again unguarded for longer.
var stops = [
  { name: '${name}-sent', metric: 'TxBytes', most: maxBytesSent }
  { name: '${name}-requests', metric: 'Requests', most: maxRequests }
]
var warnings = filter([
  { name: '${appName}-warning-sent', metric: 'TxBytes', most: warnAtBytesSent }
  { name: '${appName}-warning-requests', metric: 'Requests', most: warnAtRequests }
], warning => warning.most > 0)

resource app 'Microsoft.App/containerApps@2024-03-01' existing = {
  name: appName
}

resource shutOff 'Microsoft.Logic/workflows@2019-05-01' = {
  name: name
  location: location
  identity: { type: 'SystemAssigned' }
  properties: {
    state: 'Enabled'
    definition: {
      '$schema': 'https://schema.management.azure.com/providers/Microsoft.Logic/schemas/2016-06-01/workflowdefinition.json#'
      contentVersion: '1.0.0.0'
      triggers: {
        alert: { type: 'Request', kind: 'Http', inputs: { schema: {} } }
      }
      actions: {
        // The alerts call again when they clear, which must not stop an app that was started again.
        whenFired: {
          type: 'If'
          runAfter: {}
          expression: {
            and: [ { equals: [ '@triggerBody()?[\'data\']?[\'essentials\']?[\'monitorCondition\']', 'Fired' ] } ]
          }
          actions: {
            stop: {
              type: 'Http'
              inputs: {
                method: 'POST'
                uri: '${environment().resourceManager}${substring(app.id, 1)}/stop?api-version=2024-03-01'
                authentication: { type: 'ManagedServiceIdentity', audience: environment().resourceManager }
                retryPolicy: { type: 'exponential', count: 6, interval: 'PT10S' }
              }
              // Azure answers that the stop has begun. Asking whether it finished needs a wider permission.
              operationOptions: 'DisableAsyncPattern'
            }
          }
          else: { actions: {} }
        }
      }
    }
  }
}

resource mayStop 'Microsoft.Authorization/roleDefinitions@2022-04-01' = {
  name: guid(resourceGroup().id, name)
  properties: {
    roleName: '${name} (${resourceGroup().name})'
    description: 'May stop a container app, and nothing else.'
    type: 'CustomRole'
    permissions: [ { actions: [ 'Microsoft.App/containerApps/stop/action' ] } ]
    assignableScopes: [ resourceGroup().id ]
  }
}

resource shutOffMayStop 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(app.id, name)
  scope: app
  properties: {
    roleDefinitionId: mayStop.id
    principalId: shutOff.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource callShutOff 'Microsoft.Insights/actionGroups@2023-01-01' = {
  name: name
  location: 'global'
  properties: {
    enabled: true
    groupShortName: 'shut-off'
    logicAppReceivers: [
      {
        name: 'stop'
        resourceId: shutOff.id
        callbackUrl: listCallbackUrl('${shutOff.id}/triggers/alert', '2019-05-01').value
        useCommonAlertSchema: true
      }
    ]
  }
}

resource stopAlerts 'Microsoft.Insights/metricAlerts@2018-03-01' = [for alert in stops: {
  name: alert.name
  location: 'global'
  properties: {
    description: 'STOPS ${appName}: over ${alert.most} (${alert.metric}) in six hours. Start it again by hand once the flood has passed.'
    enabled: true
    severity: 0
    scopes: [ app.id ]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT6H'
    autoMitigate: true
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          criterionType: 'StaticThresholdCriterion'
          name: 'limit'
          metricName: alert.metric
          operator: 'GreaterThan'
          threshold: alert.most
          timeAggregation: 'Total'
        }
      ]
    }
    actions: map(concat([ callShutOff.id ], told), group => { actionGroupId: group })
  }
  // An alert that fires before the Logic App may stop the app would do nothing, and not fire again.
  dependsOn: [ shutOffMayStop ]
}]

resource warningAlerts 'Microsoft.Insights/metricAlerts@2018-03-01' = [for alert in warnings: {
  name: alert.name
  location: 'global'
  properties: {
    description: '${appName}: over ${alert.most} (${alert.metric}) in an hour. It is stopped if this goes on.'
    enabled: true
    severity: 2
    scopes: [ app.id ]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT1H'
    autoMitigate: true
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          criterionType: 'StaticThresholdCriterion'
          name: 'limit'
          metricName: alert.metric
          operator: 'GreaterThan'
          threshold: alert.most
          timeAggregation: 'Total'
        }
      ]
    }
    actions: map(told, group => { actionGroupId: group })
  }
}]
