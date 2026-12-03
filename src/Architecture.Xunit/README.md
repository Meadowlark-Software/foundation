# Meadowlark.Foundation.Architecture.Xunit

xUnit v3 assertions for the checks in `Meadowlark.Foundation.Architecture`.

```csharp
[Fact]
public Task ClassesAreSealed() => ArchitectureAssert.PassesAsync(
    new SealedCheck(typeof(SomeType).Assembly.GetTypes(), exceptions: []),
    TestContext.Current.CancellationToken);
```

`PassesAsync` fails when the check inspected nothing, as well as when it found violations, listing every violation.
