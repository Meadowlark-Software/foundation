# Feedback on the shared agent rules

Rules found unclear, contradictory, missing or wrong for a library repository while working here. Each entry cites the
rule, says what happened, and suggests a change. To be taken back to `documents`, and removed once folded in there.

- **`csharp 5` and `12`, for a test helper in a package that is not only for tests.** `ProjectHost`, in
  `Meadowlark.Foundation.AppHost`, builds a service's host in a test: it resolves an `IAsyncStartupValidator` from that
  host's container and is a static that runs an entry point, which `5` and `12` reserve for a composition root and
  pure functions. It sits in the AppHost package because that is the only one that already depends on Aspire, and a
  `.Testing` package of its own would need a first release by hand. The rules skip `IsTestSupportProject` libraries
  whole; suggest they also skip a namespace such as `*.Testing` inside a package, or say which package a helper that
  tests what one package builds belongs in.
