# A job on Docker Compose is marked by the app host and scheduled by the server

**Question.** `WithServicesRestartedUnlessStopped` spares only a service that another one waits for to complete, so any
other job starts again forever: in a trial, one that only echoes started 62 times in six seconds. The apps have three
kinds of job: run on each deploy, started by hand, and run every 15 minutes with no overlap and no retry. How should an
app host say so, and what keeps the schedule, which Compose cannot?

**Choice.** `PublishAsComposeJob(ComposeJobStart)` sets `restart: "no"`. `OnDeploy` adds nothing else, because each
`docker compose up` starts an exited container again. `OnRequest` also puts the job in the profile `on-request`, which
`up` skips. By hand and on a schedule are one case: both are `docker compose run --rm --no-deps <job>`, and the server's
cron runs it under `flock --nonblock` and `timeout`. The README shows the line; Foundation writes no cron file.

**Reason.** The alternatives for the schedule were:

- **A scheduler in a container**, such as Ofelia or supercronic. It needs Docker's socket, which is root on the server,
  and is one more image to trust and update.
- **A process that never exits**, with `AddScheduledJob` of `Meadowlark.Foundation.Jobs`. It holds memory between runs on
  a small server, and makes the job a different program on Compose than on Azure.
- **A loop with a sleep** as the container's command. It drifts, needs a shell in the image, and hides failures.
- **A systemd timer.** It prevents overlap itself, but takes two files where cron takes one line. It works with
  `OnRequest` unchanged, so a server may use one instead.
- **A schedule in the app host**, written out as a cron file. It would have to know the server's folder, its settings
  file, and its user, which are not known when the app host publishes.

Trials with Docker Compose 5.8.1 on Podman settled the rest:

- `run` without `--no-deps` starts the migration job again on every run.
- `up` during a run leaves the run alone, with `--remove-orphans` too.
- `up --wait` fails when a job exits, even with 0, so the README names `docker compose wait`.
- `timeout` ends the container with the command, so a hung run does not hold the lock forever.

**Revisit** if Compose gains a scheduler, or if the apps' cron lines start to differ only in their names.
