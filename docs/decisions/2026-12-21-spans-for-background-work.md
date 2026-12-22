# Background work is traced by the package that runs it

**Question.** A request's database commands share the trace ASP.NET Core starts for it. A job's had nothing above them,
so each command was a trace of its own, and Finch started an activity by hand in two of its jobs. Who should start the
span, and how does an outbox delivery relate to the request that saved its event?

**Choice.**

- `Jobs` starts one for each scheduled pass and run-once job, and the outbox one for each delivery, on activity sources
  with the same names as their meters. `AddServiceDefaults` subscribes to `Meadowlark.Foundation.*`, as it does for
  meters. A pass that the job holds off starts none.
- A delivery's span is a child of the pass that made it, and does not name the request that saved the event.

Leaving the spans to each service was the alternative to the first, which is what Finch did and the other services did
without. Storing the request's trace context on the outbox row and linking to it was the alternative to the second; it
adds a column, so every service with an outbox would need a migration.

**Reason.** Activity sources are in the base class library, so neither package takes a dependency, and nothing is
recorded when nothing listens.

**Revisit** when following an event from its request to its delivery is worth the migration.
