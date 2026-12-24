namespace Meadowlark.Foundation.Processes.Tests;

public sealed class LoadedModuleTests
{
    private static readonly ModuleImage Image = new("target.exe", 0x10000, 0x2000);

    private int _reads;

    [Fact]
    public void ABuildReadOnDemandIsReadWhenFirstNeededAndOnlyOnce()
    {
        var module = OnDemand("1.2.3");

        Assert.Equal("target.exe", module.Image.Module);
        Assert.Equal(0, _reads);

        Assert.Equal("1.2.3", module.Build);
        Assert.Equal("1.2.3", (module with { }).Build);
        Assert.EndsWith(" build 1.2.3", module.ToString(), StringComparison.Ordinal);
        Assert.Equal(1, _reads);
    }

    [Fact]
    public void AModuleIsEqualToAnotherWithTheSameImageAndBuildHoweverTheBuildIsRead()
    {
        var module = OnDemand("1.2.3");
        var same = new LoadedModule(Image, "1.2.3");

        Assert.Equal(same.GetHashCode(), module.GetHashCode());
        Assert.Equal(0, _reads);

        Assert.Equal(same, module);
        Assert.NotEqual(new LoadedModule(Image, "1.2.4"), module);
        Assert.NotEqual(new LoadedModule(Image, null), module);
    }

    [Fact]
    public void ModulesWithDifferentImagesAreUnequalWithoutReadingABuild()
    {
        Assert.NotEqual(new LoadedModule(Image with { BaseAddress = 0x20000 }, "1.2.3"), OnDemand("1.2.3"));
        Assert.Equal(0, _reads);
    }

    [Fact]
    public void ABuildSetOnACopyReplacesTheOneReadOnDemand()
    {
        var module = OnDemand("1.2.3");

        Assert.Equal("2.0.0", (module with { Build = "2.0.0" }).Build);
        Assert.Equal(0, _reads);
        Assert.Equal("1.2.3", module.Build);
    }

    private LoadedModule OnDemand(string build) =>
        LoadedModule.WithBuildReadOnDemand(Image, () =>
        {
            _reads++;
            return build;
        });
}
