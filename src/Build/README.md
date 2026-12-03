# Meadowlark.Foundation.Build

Shared build settings for Meadowlark .NET repositories. Referencing the package turns on:

- warnings as errors, nullable reference types, the latest C# version and XML documentation files;
- the `Recommended` .NET analysis mode, with the naming, cancellation, logging and culture analyzers as errors;
- C# code style and naming rules, enforced in the build;
- a banned API list that rejects ambient time, files, environment, console, processes and unseeded randomness, in
  favor of an injected `TimeProvider`, `IFileSystem`, `IEnvironment` and `Random`.

Test projects (`IsTestProject` is `true`) may leave public test classes undocumented.

## Use

Reference the package from the repository's root `Directory.Build.props`, so every project references it directly:

```xml
<ItemGroup>
  <PackageReference Include="Meadowlark.Foundation.Build" PrivateAssets="all" />
</ItemGroup>
```

The package's settings load after `Directory.Build.props`, so a repository cannot weaken them there.
