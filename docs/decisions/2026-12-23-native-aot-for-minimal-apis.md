# The web packages support native AOT for minimal APIs only

**Question.** A small app that starts on demand wants native AOT, which starts it in about a third of the time and halves
its idle memory. Published that way, an app using `Web` and `Web.SignIn` failed to start. How much should the packages
support?

**Choice.**

- `Web`, `Web.SignIn`, `Jobs`, and the parts of `Hosting` and `Platform` they use work with native AOT, for minimal APIs.
  Controllers, `AddSettings`, `SettingsReader`, and `JsonDefaults.Options` do not. The last three are marked, so the
  compiler tells an app that uses them.
- The packages' own settings are bound by `PlainSettings`, a small binder that throws on a property it cannot bind.
- The packages add their JSON contexts after the app's, so an app that reads types by reflection sees no change.
- Validation still reads data annotations by reflection. In a trimmed app, `MapApi` stops the start for a type that no
  JSON context lists, unless it is marked `[SkipValidation]`.
- `scripts/check-native.sh` runs one app on the .NET runtime and with native AOT, and expects the same answers from both.

**Reason.**

- The configuration binder's source generator does not set `init` properties, and gives no warning. With it, every
  setting kept its default, including who may sign in. Making the settings mutable to suit it was the other way.
- A validation rule that trimming removes is skipped with no warning: a broken `[Range]` on a type with its own `BindAsync`
  was answered 200. A type in a JSON context keeps its properties, because the generated code names them, so the check at
  startup looks for that.
- ASP.NET Core does not support controllers with native AOT.

**Revisit** when the binder's generator sets `init` properties, which would let `PlainSettings` go, or when an app needs
nested settings with native AOT.
