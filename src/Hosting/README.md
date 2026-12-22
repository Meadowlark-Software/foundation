# Meadowlark.Foundation.Hosting

Use this package to check settings when a host starts, read a developer's local settings file, identify a signed-in
person, and detect the OpenAPI document build.

```csharp
builder.AddLocalSettings();
var market = builder.AddSettings<MarketSettings>("Market");
```

The builder extensions are in `Meadowlark.Foundation.Hosting.DependencyInjection`.

## Settings

`AddSettings` binds a section to a record, checks it, registers it as a singleton, and returns it. Declare what is valid
with data annotations, and implement `ICheckedSettings` for what they cannot express:

```csharp
public sealed record MarketSettings : ICheckedSettings
{
    [Range(1, 60)]
    public int ScanIntervalMinutes { get; init; } = 10;

    public IReadOnlyList<LocationSettings> Locations { get; init; } = [];

    public void Check(SettingsCheck check) =>
        check.Require(ScanIntervalMinutes >= 5, nameof(ScanIntervalMinutes), "at least 5")
            .Each(nameof(Locations), Locations);
}
```

`SettingsReader` reads and checks a section without registering it and, for tests, lists the problems with settings
created in code. If you bind sections yourself, check them with `SettingsCheck`.

## Local settings

`AddLocalSettings` reads `appsettings.Local.json` in Development only, so that a developer can change settings on their
own machine. Call it before `AddSettings`, and exclude the file from source control and from publishing:

```xml
<Content Update="appsettings.Local.json" CopyToPublishDirectory="Never" />
```

## Signed-in person

`PersonKey` returns the key that identifies a signed-in person, and `RequiredPersonKey` does the same for an endpoint
that requires one. Store a person's data under this key, never under their name alone.

```csharp
var owner = user.RequiredPersonKey();
```

`IPersonSignOuts.SignOutEverywhereAsync` ends every session of the person with a key. The package that keeps the
sessions, `Meadowlark.Foundation.Web` or `Meadowlark.Foundation.Persistence.Postgres`, registers it.

## API document build

`ApiDocumentBuild.IsRunning` is `true` in the process that writes an API's OpenAPI document at build time. That process
has no server, database, or secrets, so check it before code that reaches outside the process at startup.
