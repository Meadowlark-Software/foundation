# Meadowlark.Foundation.Architecture.Xunit

xUnit v3 assertions for the checks in `Meadowlark.Foundation.Architecture`.

```csharp
[Fact]
public Task EveryProjectIsInTheSolution() => ArchitectureAssert.PassesAsync(
    new SolutionCheck(new PhysicalFileSystem(), repositoryRoot, "Concerts.slnx", exceptions: []),
    TestContext.Current.CancellationToken);
```

`PassesAsync` fails when the check inspected nothing, as well as when it found violations, listing every violation.
