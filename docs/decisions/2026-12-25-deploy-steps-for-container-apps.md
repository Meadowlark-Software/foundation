# Deploy steps check revisions and run jobs, each by its own call

**Question.** Factor's workflow waits, after `aspire deploy`, for every container app's new revision to be ready, because
a deployment once passed although the worker's revision refused a setting and never ran. Finch's script starts an import
job after its deploy and waits for it. Quartermaster does both by hand. Should `AppHost.Azure` do them, and how?

**Choice.**

- `WithRevisionCheck` on the Container Apps environment adds one step that waits for every app in it. Its rules are those
  Factor's script proved: `latestReadyRevisionName` must equal `latestRevisionName`, and a revision that is `Failed` or
  `ActivationFailed` ends the wait at once.
- `RunContainerAppJobOnDeploy` on a job adds a step that runs it, with the code that runs the migration job.
- Neither is on by default, and neither changes how the resource is published. A job is still published with Aspire's own
  call, so a scheduled job can also run on each deployment.

**Reason.** A step in the pipeline works for every way of running `aspire deploy`, from a workflow or a laptop, with the
identity Aspire already has. A check for each app was the alternative to one for the environment, but an app that is
added later would then go unchecked. The check is not the default because it can add minutes to a deployment, and fails
one that used to pass.

A job runs beside the services rather than before them. The migration job is the case that must come first, and it
already does.

**Revisit** if Aspire waits for revisions itself, and then remove the check; or if an app needs a job to finish before a
service is updated.
