# The Build package's rules are warnings that the build fails on

**Question.** The global analyzer config set each rule to `error`. A repository being converted to the rules could not
count its failures with `-p:TreatWarningsAsErrors=false`, since an error in one project stopped its dependents from
building, so `MeadowlarkCountOnly` rewrote every `error` in a copy of the config to `warning`, and a test held every
error to the two forms the rewrite knew. Should the rules stay errors?

**Choice.** Every rule is `warning`, and `TreatWarningsAsErrors`, which the package already turns on, fails the build
on them. `MeadowlarkCountOnly` now only turns `TreatWarningsAsErrors` off, and writes the mode to a file the compiler
takes as an input, so that the next build in the other mode compiles again rather than finding the project up to date
and reporting nothing.

**Reason.** The build fails exactly as before, with one less copy of the config and no rule about how a severity is
written. The cost is that an editor shows a broken rule as a warning, and a project that turns `TreatWarningsAsErrors`
off no longer fails on the rules; `AGENTS 17` already requires it on.

**Revisit** if a consumer needs to turn `TreatWarningsAsErrors` off for its own reasons while keeping the rules as
errors.
