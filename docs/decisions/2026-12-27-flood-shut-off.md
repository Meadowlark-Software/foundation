# The app host writes the flood shut-off's template, and a person applies it

**Question.** Factor stops its site when a flood of traffic would raise its Azure bill, with a Bicep template of its own:
two metric alerts call a Logic App, whose identity may only stop that one container app. Finch and Quartermaster need the
same. How should a project get it, and with which limits?

**Choice.**

- `WithFloodShutOff` on a service checks the project's limits and adds a step to `aspire publish`, which writes the
  template with the app's name and limits filled in. A person applies it with `az deployment group create`.
- `aspire deploy` does not apply it, and the template is not in the model or in `main.bicep`.
- The two limits have no defaults. The guide gives Factor's, 5 GB and 500,000 requests in six hours, as a start.
- The window is six hours and is not an option.
- The alerts that only warn, at lower limits over an hour, are included and off by default.
- The resources have the names that Factor's template gave them, so applying this one there updates them in place.

**Reason.** The template creates a custom role with one permission. The identity that deploys from GitHub has Contributor
and Role Based Access Control Administrator, which can assign roles but not create them, so a deployment that included the
template is expected to fail. Letting that identity create roles would give every deployment more power than the app needs.

Azure's built-in *Container Apps Operator* role also covers stopping an app, and the deploying identity could assign it, so
`aspire deploy` could apply the whole template. It was not chosen, because by its definition it also lets the Logic App
read the app's secrets, open a console in its container, and act on it in every other way. That is a lot to give for one
command run by hand, once for each app and again when a limit changes. It was read, not tried.

The other ways for a project to get the template were worse:

- A file in the repository template reaches only new repositories, and each copy then changes on its own.
- A file in the package has no fixed path in the project that uses it, and its limits would be command-line parameters
  that nothing checks or records.

A limit is a choice about the project's bill and its ordinary traffic, as `WithLogAnalyticsLimits`' figures are, and a
wrong one takes the site offline, so the project states it. A shorter window would let a flood just under an hourly limit
cost six times as much a month, and a longer one leaves the app unguarded for longer after it is started again: an alert
that fired does not fire again until the flood has left its window. The warnings cover some of that gap, and cost one more
resource in the template.

The step writes the file through Aspire's `AzureBicepResource` rather than an `IFileSystem`, so that `AppHost.Azure` needs
no reference to `Platform` for one file. Aspire does not create the folder there, so the step runs after the one that
writes the rest of the Bicep.

**Revisit** if Azure offers a spending limit on pay-as-you-go subscriptions, or a built-in role that may only stop a
container app: `aspire deploy` could then apply the template. Revisit the built-in role above if templates applied by hand
fall behind their app hosts' limits, and the reference to `Platform` if `AppHost.Azure` writes another file.
