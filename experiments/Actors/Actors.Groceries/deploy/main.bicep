// The grocery app on Azure Container Apps, as one container that stops while nobody uses it. The README says how to deploy it.
targetScope = 'resourceGroup'

@description('The name of the app, which is part of its address.')
param name string = 'groceries'

param location string = resourceGroup().location

@description('The image to run, such as myregistry.azurecr.io/groceries:1.')
param image string

@description('The user name for the image\'s registry. Leave it empty for an image that anyone may pull.')
param registryUser string = ''

@secure()
param registryPassword string = ''

@description('Who may use the app, each by an email address or by the ID that the provider knows them by.')
@minLength(1)
param people string[]

@description('The address of the sign-in provider.')
param authority string = 'https://accounts.google.com'

@description('The client ID that the provider gave the app.')
param clientId string

@description('The client secret that the provider gave the app.')
@secure()
param clientSecret string

@description('The NATS server that keeps the data.')
param natsUrl string = 'tls://connect.ngs.global'

@description('The text of the credentials file for that server.')
@secure()
param natsCredentials string

@description('The most that the states, and each stream of events, may take on that server, in bytes.')
param natsMostBytes int = 268435456

@description('A domain of your own that also leads to the app, if there is one.')
param ownHost string = ''

var hasRegistryLogin = !empty(registryUser)
var ownAddress = '${name}.${environment.properties.defaultDomain}'

resource environment 'Microsoft.App/managedEnvironments@2025-01-01' = {
  name: '${name}-env'
  location: location
  properties: {}
}

resource app 'Microsoft.App/containerApps@2025-01-01' = {
  name: name
  location: location
  properties: {
    managedEnvironmentId: environment.id
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        allowInsecure: false
      }
      registries: hasRegistryLogin ? [
        {
          server: split(image, '/')[0]
          username: registryUser
          passwordSecretRef: 'registry-password'
        }
      ] : []
      secrets: concat([
        { name: 'client-secret', value: clientSecret }
        { name: 'nats-credentials', value: natsCredentials }
      ], hasRegistryLogin ? [
        { name: 'registry-password', value: registryPassword }
      ] : [])
    }
    template: {
      containers: [
        {
          name: name
          image: image
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: concat(map(people, (person, index) => { name: 'SignIn__OpenId__AllowedPeople__${index}', value: person }), [
            { name: 'SignIn__OpenId__Authority', value: authority }
            { name: 'SignIn__OpenId__ClientId', value: clientId }
            { name: 'SignIn__OpenId__ClientSecret', secretRef: 'client-secret' }
            { name: 'Nats__Url', value: natsUrl }
            { name: 'Nats__Credentials', secretRef: 'nats-credentials' }
            { name: 'Nats__MostBytes', value: string(natsMostBytes) }
            { name: 'AllowedHosts', value: empty(ownHost) ? ownAddress : '${ownAddress};${ownHost}' }

            // Only the ingress can reach the container, so what it says of the visitor is so.
            { name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED', value: 'true' }
            { name: 'ForwardedHeaders__TrustAnyProxy', value: 'true' }
          ])
        }
      ]
      scale: { minReplicas: 0, maxReplicas: 1 }
    }
  }
}

output address string = 'https://${ownAddress}'

@description('To be registered with the sign-in provider.')
output redirectUri string = 'https://${ownAddress}/signin-oidc'
