using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class RegistrationCheckTests
{
    private static readonly Type[] SampleTypes =
        [typeof(Samples.IBehavior), typeof(Samples.RegisteredBehavior), typeof(Samples.UnregisteredBehavior)];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ABehaviorTypeTheMethodDoesNotRegisterIsAViolation()
    {
        var result = await new RegistrationCheck(SampleTypes, services => Samples.AddSampleServices(services), []).RunAsync(Token);

        Assert.Equal(typeof(Samples.UnregisteredBehavior).FullName, Assert.Single(result.Violations).Subject);
        Assert.Equal(2, result.Inspected.Count);
    }

    [Fact]
    public async Task RegisteringEveryBehaviorTypePasses()
    {
        var result = await new RegistrationCheck(
            SampleTypes,
            services => Samples.AddSampleServices(services).AddSingleton<Samples.IBehavior, Samples.UnregisteredBehavior>(),
            []).RunAsync(Token);

        Assert.True(result.Passed);
    }

    [Fact]
    public async Task AFactoryRegistrationIsAViolation()
    {
        var result = await new RegistrationCheck(
            [typeof(Samples.IBehavior), typeof(Samples.RegisteredBehavior)],
            services => Samples.AddSampleServices(services).AddSingleton<Samples.IBehavior>(_ => new Samples.RegisteredBehavior()),
            []).RunAsync(Token);

        Assert.Contains("factory lambda", Assert.Single(result.Violations).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFactoryForAServiceTypeTheLibraryDoesNotDeclareIsLeftAlone()
    {
        var result = await new RegistrationCheck(
            [typeof(Samples.IBehavior), typeof(Samples.RegisteredBehavior)],
            services => Samples.AddSampleServices(services).AddSingleton<IComparer<string>>(_ => StringComparer.Ordinal),
            []).RunAsync(Token);

        Assert.True(result.Passed);
    }
}
