# Meadowlark.Foundation.Hosting

Settings checked when the host starts, a developer's local settings file, the key that identifies a signed-in person,
and detection of the OpenAPI document build.

```csharp
builder.AddLocalSettings();
var market = builder.AddSettings<MarketSettings>("Market");
```

The builder extensions are in `Meadowlark.Foundation.Hosting.DependencyInjection`.

## Settings

`AddSettings` binds a section to a record, checks it, registers it as a singleton and returns it for the composition
root. The host fails to start, with one message naming every problem by its configuration key, when the section has a
key no property reads, a value fails a data annotation, or the record's `ICheckedSettings.Check` records a problem:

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

`SettingsReader` reads and checks a section without registering it, and lists the problems with settings made in code,
for tests. A package that binds sections itself checks them with `SettingsCheck`.

## Local settings

`AddLocalSettings` reads `appsettings.Local.json` in Development only, so a developer can change settings for their own
machine. Call it before `AddSettings`, keep the file out of source control, and keep it out of publishing:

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
sessions registers it: `Meadowlark.Foundation.Web` or `Meadowlark.Foundation.Persistence.Postgres`.

## API document build

`ApiDocumentBuild.IsRunning` is `true` in the process that writes an API's OpenAPI document at build time, which has no
server, database or secrets. Code that would reach outside the process at startup checks it first.
