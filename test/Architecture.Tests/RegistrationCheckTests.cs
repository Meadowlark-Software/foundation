using Meadowlark.Foundation.Platform.DependencyInjection;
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
    public async Task ARecordThatImplementsAnInterfaceIsDataNotABehaviorType()
    {
        var result = await new RegistrationCheck([typeof(Samples.IReader), typeof(Samples.ReaderSettings)], _ => { }, []).RunAsync(Token);

        Assert.Empty(result.Violations);
        Assert.Empty(result.Inspected);
    }

    [Fact]
    public async Task AViolationNamesTheTypeOnceBeforeItsMessage()
    {
        var result = await new RegistrationCheck(SampleTypes, services => Samples.AddSampleServices(services), []).RunAsync(Token);

        Assert.Equal(
            $"{typeof(Samples.UnregisteredBehavior).FullName}: is a behavior type, but the registration method does not register it",
            Assert.Single(result.Violations).ToString());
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
    public async Task ATypedClientRegisteredAsItsInterfaceCountsAsRegisteredByType()
    {
        var result = await new RegistrationCheck(
            [typeof(Samples.IPriceSource), typeof(Samples.HttpPriceSource)],
            services => services.AddHttpClient<Samples.IPriceSource, Samples.HttpPriceSource>(),
            []).RunAsync(Token);

        Assert.True(result.Passed, string.Join("; ", result.Violations));
        Assert.Equal(typeof(Samples.HttpPriceSource).FullName, Assert.Single(result.Inspected));
    }

    [Fact]
    public async Task ATypeARegisteredFactoryMakesCountsAsRegistered()
    {
        var result = await new RegistrationCheck(
            [typeof(Samples.IReader), typeof(Samples.FileReader), typeof(Samples.IReaderFactory), typeof(Samples.FileReaderFactory)],
            services => services.AddSingleton<Samples.IReaderFactory, Samples.FileReaderFactory>(),
            []).RunAsync(Token);

        Assert.True(result.Passed, string.Join("; ", result.Violations));
        Assert.Equal(2, result.Inspected.Count);
    }

    [Fact]
    public async Task ATypeMadeByAnUnregisteredFactoryIsNotRegistered()
    {
        var result = await new RegistrationCheck(
            [typeof(Samples.IReader), typeof(Samples.FileReader), typeof(Samples.IReaderFactory), typeof(Samples.FileReaderFactory)],
            _ => { },
            []).RunAsync(Token);

        Assert.Equal(
            [typeof(Samples.FileReader).FullName, typeof(Samples.FileReaderFactory).FullName],
            result.Violations.Select(violation => violation.Subject).Order());
    }

    [Fact]
    public async Task ATypedClientWithoutAnInterfaceIsNotAFactoryLambda()
    {
        var result = await new RegistrationCheck(
            [typeof(Samples.IBehavior), typeof(Samples.RegisteredBehavior), typeof(Samples.HttpQuoteClient)],
            services =>
            {
                Samples.AddSampleServices(services);
                services.AddHttpClient<Samples.HttpQuoteClient>(http => http.BaseAddress = new Uri("https://quotes.test"));
            },
            []).RunAsync(Token);

        Assert.True(result.Passed, string.Join("; ", result.Violations));
    }

    [Fact]
    public async Task ForwardingToARegisteredImplementationPasses()
    {
        var result = await new RegistrationCheck(
            [typeof(Samples.IBehavior), typeof(Samples.ISecondBehavior), typeof(Samples.TwoPortBehavior)],
            services => services.AddSingleton<Samples.TwoPortBehavior>()
                .Forward<Samples.IBehavior, Samples.TwoPortBehavior>()
                .Forward<Samples.ISecondBehavior, Samples.TwoPortBehavior>(),
            []).RunAsync(Token);

        Assert.True(result.Passed, string.Join("; ", result.Violations.Select(violation => violation.Message)));
        Assert.Equal(typeof(Samples.TwoPortBehavior).FullName, Assert.Single(result.Inspected));
    }

    // DistributedCacheSignOuts was once registered this way, so its two services resolved instances that did not share
    // state.
    [Theory]
    [InlineData(ServiceLifetime.Singleton)]
    [InlineData(ServiceLifetime.Scoped)]
    public async Task ATypeRegisteredByTypeForTwoServicesIsAViolation(ServiceLifetime lifetime)
    {
        var result = await TwiceRegistered(lifetime).RunAsync(Token);

        var violation = Assert.Single(result.Violations);
        Assert.Equal(typeof(Samples.TwoPortBehavior).FullName, violation.Subject);
        Assert.Contains("an instance for each", violation.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATransientRegisteredForTwoServicesPasses()
    {
        var result = await TwiceRegistered(ServiceLifetime.Transient).RunAsync(Token);

        Assert.True(result.Passed, string.Join("; ", result.Violations));
    }

    [Fact]
    public async Task AFactoryThatResolvesAnotherRegistrationByHandIsStillAViolation()
    {
        var result = await new RegistrationCheck(
            [typeof(Samples.IBehavior), typeof(Samples.ISecondBehavior), typeof(Samples.TwoPortBehavior)],
            services => services.AddSingleton<Samples.TwoPortBehavior>()
                .Forward<Samples.IBehavior, Samples.TwoPortBehavior>()
                .AddSingleton<Samples.ISecondBehavior>(provider => provider.GetRequiredService<Samples.TwoPortBehavior>()),
            []).RunAsync(Token);

        Assert.Equal(typeof(Samples.ISecondBehavior).FullName, Assert.Single(result.Violations).Subject);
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

    [Theory]
    [InlineData(typeof(Samples.OpenReader))]
    [InlineData(typeof(Samples.OpenFileReader))]
    public async Task ADelegateMayBeRegisteredWithALambdaAndWhatItReturnsCountsAsRegistered(Type opener)
    {
        var result = await new RegistrationCheck(
            [typeof(Samples.IReader), typeof(Samples.FileReader), opener],
            services => services.AddSingleton(opener, _ => Delegate.CreateDelegate(opener, new Samples.FileReaderFactory(), "ReaderFor")),
            []).RunAsync(Token);

        Assert.True(result.Passed, string.Join("; ", result.Violations));
        Assert.Equal(typeof(Samples.FileReader).FullName, Assert.Single(result.Inspected));
    }

    [Theory]
    [InlineData(typeof(Samples.ReaderSession))]
    [InlineData(typeof(Samples.AsyncReaderSession))]
    public async Task ATypeAComposerConstructsCountsAsRegistered(Type composer)
    {
        var result = await new RegistrationCheck([typeof(Samples.IReader), typeof(Samples.FileReader)], _ => { }, composers: [composer]).RunAsync(Token);

        Assert.True(result.Passed, string.Join("; ", result.Violations));
    }

    [Fact]
    public async Task ATypeConstructedByATypeThatIsNotNamedAsAComposerIsAViolation()
    {
        var result = await new RegistrationCheck(
            [typeof(Samples.IReader), typeof(Samples.FileReader), typeof(Samples.ReaderSession)],
            services => services.AddSingleton<Samples.ReaderSession>(),
            []).RunAsync(Token);

        Assert.Equal(typeof(Samples.FileReader).FullName, Assert.Single(result.Violations).Subject);
    }

    [Fact]
    public async Task AComposerThatConstructsNoBehaviorTypeIsAViolation()
    {
        var result = await new RegistrationCheck(
            [typeof(Samples.IBehavior), typeof(Samples.RegisteredBehavior)],
            services => Samples.AddSampleServices(services),
            composers: [typeof(Samples.ReaderSession)]).RunAsync(Token);

        Assert.Equal(typeof(Samples.ReaderSession).FullName, Assert.Single(result.Violations).Subject);
    }

    private static RegistrationCheck TwiceRegistered(ServiceLifetime lifetime) => new(
        [typeof(Samples.IBehavior), typeof(Samples.TwoPortBehavior)],
        services =>
        {
            services.Add(new ServiceDescriptor(typeof(Samples.TwoPortBehavior), typeof(Samples.TwoPortBehavior), lifetime));
            services.Add(new ServiceDescriptor(typeof(Samples.IBehavior), typeof(Samples.TwoPortBehavior), lifetime));
        },
        []);
}
