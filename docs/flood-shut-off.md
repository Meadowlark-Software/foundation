# Stopping an app in a flood

Azure bills the data a container app sends and the requests it takes, and a pay-as-you-go subscription has no spending
limit. `WithFloodShutOff` in `Meadowlark.Foundation.AppHost.Azure` bounds both: past a limit, Azure stops the app, and
it stays stopped until someone starts it. Use it for an app whose bill matters more than its being online.

Two alerts look at the app's traffic over the last six hours, every five minutes. When one fires, it calls a Logic App,
whose only permission is to stop that one app. [The decision](decisions/2026-12-27-flood-shut-off.md) says why it works
this way.

It does not bound what the app costs while it runs, or its logs: call `PublishAsOneContainerAppReplica` and
`WithLogAnalyticsLimits` too.

## Turn it on

1. Choose the limits. Look up the app's busiest six hours in the portal, under the container app's *Metrics*, as the sum
   of *Network Out Bytes* and of *Requests*, and choose at least ten times as much. For an app with few users, 5 GB and
   500,000 requests are a good start.

2. To be emailed, create an action group in the app's resource group, or use one it has:

   ```bash
   az monitor action-group create -g <resource group> -n orders-maintainer --short-name orders --action email me <address>
   ```

3. Call `WithFloodShutOff` on the service in the app host. The warnings are optional, look at the last hour, and need an
   action group:

   ```csharp
   api.WithFloodShutOff(new FloodShutOffOptions
   {
       MaxSentInGb = 5,
       MaxRequests = 500_000,
       ActionGroupName = "orders-maintainer",
       WarnAtSentInGb = 1,
       WarnAtRequests = 50_000,
   });
   ```

4. Deploy the app, if it is not deployed yet: the template needs it to exist.

5. Write the template and apply it. It creates a role, so sign in to `az` as someone with the Owner role on the resource
   group, or with Contributor and User Access Administrator. The identity a workflow deploys with usually may not create
   roles; do not give it more power for this.

   ```bash
   aspire publish -o <empty folder>
   ```

   ```bash
   az deployment group create -g <resource group> -n flood-shut-off --template-file <empty folder>/orders-api-flood-shut-off.module.bicep
   ```

6. Check that the alert rules `orders-api-shut-off-sent` and `orders-api-shut-off-requests` are listed and enabled:

   ```bash
   az monitor metrics alert list -g <resource group> -o table
   ```

Repeat step 5 when you change the options, when a new version of the package changes the template, and when the container
app was deleted and created again. `aspire deploy` does none of this. A warning that you remove from the options stays in
Azure until you delete its alert rule, `orders-api-warning-sent` or `orders-api-warning-requests`.

To see it work, apply the template to a throwaway container app, not the real one, with a limit it soon passes:
`--parameters appName=<throwaway app> maxRequests=30`.

## Start the app again

While it is stopped, the app answers every address with Azure's own 404 page. A deployment does not start it, and
`WithRevisionCheck` might fail the deployment.

Azure counts no requests to a stopped app, so its metrics do not show whether the flood has passed. Wait a few hours if
you can. Then start the app in the portal, with *Start* on the container app, or with:

```bash
az rest --method post --url "https://management.azure.com$(az containerapp show -g <resource group> -n orders-api --query id -o tsv)/start?api-version=2024-03-01"
```

**The alert that stopped the app cannot stop it again until it clears**, which takes until the flood is more than six
hours old. Until then, only the other limit and the warnings watch the app. If the flood goes on, stop the app again, with
*Stop* in the portal, and leave it stopped.

## What was tried

On 2026-12-27, the template that this one comes from was tried on a throwaway container app with a limit of 30 requests:

- Azure stopped the app about six and a half minutes after the requests that passed the limit.
- Azure's `Requests` metric counted none of 200 requests sent to the stopped app, which suggests that they are not billed.
- A deployment left the stopped app stopped, and starting it by hand worked.

Not tried: the limit on data sent, the emails, the warnings as this template creates them, and `aspire deploy` with
`WithRevisionCheck` while the app is stopped.
