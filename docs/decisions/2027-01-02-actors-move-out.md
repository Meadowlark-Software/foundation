# The actors leave with the app that uses them

**Question.** The grocery app in `experiments/` has run on a server since 31 December 2026, so it is no longer an
experiment. It needs a repository of its own. It runs on the typed actors, also in `experiments/`, which are some fifteen
times its size. Where do they go?

**Options.**

1. **Publish the actors as packages from here.** Each change would need a release before the app could use it, and every
   package rule would apply to code that still changes often.
2. **Keep the actors here, unpublished.** The app could not build in a repository of its own.
3. **Move the actors with the app.**

**Choice.** Option 3. The app is the actors' only user, so the two change together, in one pull request. Nothing else
here used them. Their projects and the app's are at `Meadowlark-Software/groceries`, with their history, and use this
repository's packages as any other app does.

**Revisit** when a second app needs the actors. They can then become packages, here or there.
