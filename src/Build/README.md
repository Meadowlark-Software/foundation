# Meadowlark.Foundation.Build

Shared build settings for Meadowlark .NET repositories. Referencing the package turns on:

- warnings as errors, nullable reference types, the latest C# version and XML documentation files;
- the `Recommended` .NET analysis mode, with the naming, cancellation, logging and culture analyzers as errors;
- C# code style and naming rules, enforced in the build, including Meadowlark's own analyzer for abbreviations;
- a banned API list that rejects ambient time, files, environment, console, processes and unseeded randomness, in
  favor of an injected `TimeProvider`, `IFileSystem`, `IEnvironment` and `Random`;
- in a package that names its last released version, a pack that fails on a breaking change the version does not
  allow.

Test projects (`IsTestProject` is `true`) may leave public test classes undocumented.

## Use

Reference the package from the repository's root `Directory.Build.props`, so every project references it directly:

```xml
<ItemGroup>
  <PackageReference Include="Meadowlark.Foundation.Build" PrivateAssets="all" />
</ItemGroup>
```

The package's settings load after `Directory.Build.props`, so a repository cannot weaken them there.

## Abbreviations

`MF0001` reports a name declared in source that writes an abbreviation of two or more letters in capitals, and says how
to write it as a word: `IoException`, `ParseUrl`, `MaxUtf8Length`. A one-letter word is not an abbreviation, so
`CreatingADirectory` passes, and the `I` of an interface is a prefix. Overrides and interface implementations take
their names from elsewhere and are not reported. Rider reports these names too, so the IDE and the build agree.

## Breaking changes

A package project that sets `PackageValidationBaselineVersion` to the version it was last released at is compared with
that version, restored from the package feed, each time it is packed. A breaking change to its public API, such as a
removed member or a changed signature, fails the pack unless the version was raised for it: the minor version before
1.0 (`0.3.x` to `0.4.0`), the major after (`1.4.x` to `2.0.0`). Set the property after each release:

```xml
<PropertyGroup>
  <Version>0.4.0</Version>
  <PackageValidationBaselineVersion>0.3.0</PackageValidationBaselineVersion>
</PropertyGroup>
```

The check covers the public API only, not behavior.
