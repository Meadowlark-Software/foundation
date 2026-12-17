# Meadowlark.Foundation.Hosting

Settings that are checked when the host starts, a developer's local settings file, the key that identifies a signed-in
person, and detection of the OpenAPI document build.

Types are in `Meadowlark.Foundation.Hosting`; the builder extensions are in
`Meadowlark.Foundation.Hosting.DependencyInjection`.

## Settings

`AddSettings` binds a section to a record whose property defaults apply to values the section omits, checks it,
registers it as a singleton, and returns it for the composition root to use:

```csharp
var market = builder.AddSettings<MarketSettings>("Market");
var tuned = builder.AddSettings<SweepSettings>("Sweep", sweep => sweep with { BatchSize = 50 });
```

Values set in code override configuration and are checked the same way. The host fails to start, with one message that
names every problem by its configuration key, if:

- the section contains a key no property reads, at any depth, such as `Market:ScanIntervalMinute`, which binding would
  silently ignore;
- a value fails a data annotation, such as `[Range(1, 60)]`; or
- the record implements `ICheckedSettings` and its `Check` records a problem:

```csharp
public void Check(SettingsCheck check) =>
    check.Require(ScanIntervalMinutes >= 5, nameof(ScanIntervalMinutes), "at least 5")
        .Each(nameof(Locations), Locations)
        .Within(nameof(Sweep), Sweep);
```

`Each` and `Within` check the items of a list or a nested record under their own keys, such as
`Market:Locations:0:Name`. Only a dictionary's values are checked, not its keys.

`SettingsReader.Read<MarketSettings>(configuration, "Market")` reads and checks a section without registering it.
`SettingsReader.ProblemsOf(settings, "Market")` lists the problems with settings created in code, for tests.

A package that binds sections itself can check them with `new SettingsCheck("Market")`, `RejectUnknownKeys` and
`Validate`, then call `SettingsCheck.ThrowIfAny(market, orders)` to report every problem in every section at once.

## Local settings

`builder.AddLocalSettings()` reads `appsettings.Local.json` from the content root, in Development only, so a developer
can change settings for their own machine, such as `Jobs:market-sweeper:Enabled=false`. Call it before `AddSettings`.

It overrides `appsettings.json`, `appsettings.Development.json`, `{ApplicationName}.settings.json` and its Development
file; user secrets, environment variables, and the command line override it. The file is optional and is reloaded on
change unless `hostBuilder:reloadConfigOnChange` is `false`. Add it to `.gitignore` and exclude it from publishing:

```xml
<Content Update="appsettings.Local.json" CopyToPublishDirectory="Never" />
```

## Signed-in person

`user.PersonKey()` returns the person's `NameIdentifier` claim, such as an OpenID Connect provider's `sub`, or else
their `Name`, or `null` if neither is present. `user.RequiredPersonKey()` throws if no one is signed in. Store a
person's data under this key, never under their name alone.

## API document build

`ApiDocumentBuild.IsRunning` is `true` in the process that `Microsoft.Extensions.ApiDescription.Server` runs at build
time to write an API's OpenAPI document. That process starts the host with no server, database, or secrets, so code that
would reach outside the process at startup checks it first, as `Meadowlark.Foundation.Jobs` and
`Meadowlark.Foundation.Persistence.Postgres` do.
