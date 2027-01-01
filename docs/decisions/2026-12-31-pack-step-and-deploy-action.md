# A pipeline step packs a site, and an action in this repository sends it

**Question.** Each app on the shared server had the same two steps in its workflow: one gave Aspire stand-in values for
every secret, built the images, and packed them with `docker save` and `tar`; the other sent the archive over SSH. Where
should they live, so that the next app need not copy them?

**Options for packing.**

1. **A script that each app copies.** Nothing to build, but it repeats image names that the app host knows, and each new
   parameter needs another stand-in. Aspire keeps the values it is given for the next deploy from that computer.
2. **A step in Aspire's pipeline**, which has the model, the names of the images, and the container runtime.

**Options for sending.**

1. **A reusable workflow.** It is a job of its own, so an app that must generate files before the build, as
Quartermaster    does, could not do so in the same job. 2. **A composite action.** It is a step, so the app's workflow
keeps its own steps before and after it.

**Choice.** A pipeline step, `WithPackStep`, and a composite action, `actions/deploy-site`. The action is here because
this repository is public, and the apps in another organization can use no action from a private one.

- **The step reads no parameter.** When it is the step that was asked for, it takes away Aspire's rule that every
  parameter is read before a build. A test holds this, because Aspire could change how that rule is written.
- **The check runs before the images are built**, and has the rules of the server's own check, except for what a setting
  holds, which only the server knows. The server's check is still the one that protects the other sites. The two are in
  different repositories, so a rule that is added to one must be added to the other.
- **The action starts the built app host**, not the Aspire CLI, so no app has to install the CLI to deploy.
- **The action has the key that deploys the site**, so an app names it by commit, as `README.md` in `src/AppHost/` says.

**What it does not do.** It does not prepare a server or make a site's first deploy, which needs the settings. A step
that runs for several sites at once does not exist, as each app host has one.

**Tried** with the grocery app in `experiments/`, packed with Podman on a Mac, on a throwaway Ubuntu server prepared with
the server repository's scripts: a first deploy by hand, then a second version sent by the action's scripts. The server
was an ARM container, which emulates the x86 image, and there .NET crashed at a page's first request; built for ARM, the
same app served its page. The action itself has not run on GitHub. No test in CI runs its scripts; CI only lints them.

**Revisit** if Aspire gains a step that saves images to a file, or if a second server deploys in another way.
