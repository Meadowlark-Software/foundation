# Meadowlark.Foundation.Hosting

What every Meadowlark host agrees on: how a service's settings are read and checked, how a signed-in person is known, and
how to tell the build that writes an API's document. Everything is in the `Meadowlark.Foundation.Hosting` namespace;
the calls on a host's builder are in `Meadowlark.Foundation.Hosting.DependencyInjection`. Scheduled and run-once jobs are
in `Meadowlark.Foundation.Jobs`.

- **A service's own settings.** `var market = builder.AddSettings<MarketSettings>("Market")` binds the section to a
  record whose properties hold the defaults, checks it, registers it as a singleton and returns it, for the composition
  root to read as it registers the rest; `AddSettings<MarketSettings>("Market", market => market with { ... })` changes
  values in code, which win over configuration and are checked the same way. The host stops, naming every mistake by
  its configuration key in one message, when the section holds a key no property reads, at any depth, such as
  `Market:ScanIntervalMinute`, which binding would ignore; when a value breaks a data annotation, such as
  `[Range(1, 60)]`; or when the record, implementing `ICheckedSettings`, refuses it:

  ```csharp
  public void Check(SettingsCheck check) =>
      check.Require(ScanIntervalMinutes >= 5, nameof(ScanIntervalMinutes), "at least 5, because ESI keeps orders for five minutes")
          .Each(nameof(Locations), Locations)
          .Within(nameof(Sweep), Sweep);
  ```

  `Each` and `Within` check what a list or a nested record holds, under its key, such as `Market:Locations:0:Name`.
  A dictionary's keys are the service's own, so only its values are checked.
  `SettingsReader.Read<MarketSettings>(configuration, "Market")` reads and checks a section the same way without
  registering it, for code that has the configuration but no builder, or settings read more than once. A test of the
  settings themselves asks `SettingsReader.ProblemsOf(settings, "Market")`, which lists what is wrong with settings made
  in code, each as the host would name it, and is empty when nothing is. A package that binds sections itself checks
  them the same way: `new SettingsCheck("Market")` with `RejectUnknownKeys(configuration, typeof(MarketSettings))`,
  which may name more than one type when others keep their settings in the section too, and `Validate(settings)`, then
  `SettingsCheck.ThrowIfAny(market, orders)` to stop the host naming every mistake of every section at once.
- **A developer's own settings.** `builder.AddLocalSettings()` reads `appsettings.Local.json`, beside the host's
  other settings files, in Development only, so one developer can narrow what their machine runs, such as
  `Jobs:market-sweeper:Enabled=false`, without changing everyone's Development. It comes after the tracked settings
  files, `appsettings.json`, `appsettings.Development.json` and `{ApplicationName}.settings.json` and its Development
  file, and overrides them; user secrets, environment variables and the command line override it. A builder that reads
  none of those files, such as one made with its defaults off, reads it last. A missing file is fine, a change is
  reloaded as the tracked files' are (unless `hostBuilder:reloadConfigOnChange` is false), and in any other environment
  the call changes nothing. Ignore the file in `.gitignore` and keep it out of
  publish with `<Content Update="appsettings.Local.json" CopyToPublishDirectory="Never" />`. Call it before
  `AddSettings`, so the settings it reads see the file.
- **Who is signed in.** `user.PersonKey()` is the key a signed-in person is known by: their `NameIdentifier` claim,
  such as an OpenID Connect provider's `sub`, else their `Name`; `user.RequiredPersonKey()` throws when no one is.
  Keep a person's data under it, as the Web package's rate limits and the Postgres package's sessions do, never under
  their name alone.
- **The API document build.** `Microsoft.Extensions.ApiDescription.Server` writes an API's OpenAPI document at build
  time by running its `Program.cs` inside the `GetDocument.Insider` tool, which starts the host, hosted services and
  all, with no server, to read the endpoints. `ApiDocumentBuild.IsRunning` is true in that process. Code of a service's
  own that would reach outside when the host starts checks it, as `Meadowlark.Foundation.Jobs`, which runs no scheduled
  job there, and `Meadowlark.Foundation.Persistence.Postgres` do.
