using System.Net;
using System.Threading.Channels;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class CachedPersonRolesTests : IAsyncDisposable
{
    private const string Ada = "ada";
    private const string Admin = "admin";
    private const string Reader = "reader";

    private static readonly PersonRolesCaching Caching = new();

    private readonly FakeTimeProvider _clock = new();
    private readonly RolesScript _script = new();
    private readonly ServiceProvider _services;
    private readonly CachedPersonRoles<ScriptedRoles> _roles;

    public CachedPersonRolesTests()
    {
        _services = new ServiceCollection()
            .AddSingleton(_script)
            .AddScoped<ScriptedRoles>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        _roles = Cache(Caching);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _services.DisposeAsync();

    [Fact]
    public async Task AnAnswerIsUsedWithoutAskingAgainUntilItIsNoLongerFresh()
    {
        _script.Answer(Admin);
        await RolesOfAdaAsync();
        _clock.Advance(Caching.FreshFor - TimeSpan.FromSeconds(1));
        _script.Answer(Reader);

        Assert.Equal([Admin], await RolesOfAdaAsync());
        _clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal([Reader], await RolesOfAdaAsync());
        Assert.Equal(2, _script.Asked);
    }

    [Fact]
    public async Task RequestsForOnePersonAtOneMomentShareOneCallToTheSource()
    {
        var answer = _script.Hold();

        var first = _roles.RolesOfAsync(Ada, Token).AsTask();
        var second = _roles.RolesOfAsync(Ada, Token).AsTask();
        await _script.CalledAsync();
        answer.SetResult([Admin]);

        Assert.Equal([[Admin], [Admin]], await Task.WhenAll(first, second));
        Assert.Equal(1, _script.Asked);
    }

    [Fact]
    public async Task WhenTheNewAnswerIsSlowTheRecentRolesServeAndTheAnswerReplacesThemWhenItComes()
    {
        _script.Answer(Admin);
        await RolesOfAdaAsync();
        _clock.Advance(Caching.FreshFor);
        var late = _script.Hold();

        var waiting = _roles.RolesOfAsync(Ada, Token).AsTask();
        await _script.CalledAsync();
        _clock.Advance(Caching.RefreshWait);

        Assert.Equal([Admin], await waiting);
        late.SetResult([Reader]);
        Assert.Equal([Reader], await RolesOfAdaAsync());
        Assert.Equal(2, _script.Asked);
    }

    [Fact]
    public async Task WhenTheSourceCannotAnswerTheRecentRolesServeAndTheNextRequestAsksAgain()
    {
        _script.Answer(Admin);
        await RolesOfAdaAsync();
        _clock.Advance(Caching.FreshFor);
        _script.Unavailable();

        Assert.Equal([Admin], await RolesOfAdaAsync());
        _script.Answer(Reader);
        Assert.Equal([Reader], await RolesOfAdaAsync());
    }

    [Fact]
    public async Task WithNoRolesKnownAFailedAnswerIsUnavailableWithTheCachingsRetryAfter()
    {
        _script.Unavailable();

        var thrown = await Assert.ThrowsAsync<PersonRolesUnavailableException>(RolesOfAdaAsync);

        Assert.Equal(Caching.RetryAfter, thrown.RetryAfter);
    }

    [Fact]
    public async Task RolesOlderThanTheLastKnownLimitDoNotServe()
    {
        _script.Answer(Admin);
        await RolesOfAdaAsync();
        _clock.Advance(Caching.LastKnownLimit + TimeSpan.FromSeconds(1));
        _script.Unavailable();

        await Assert.ThrowsAsync<PersonRolesUnavailableException>(RolesOfAdaAsync);
    }

    [Fact]
    public async Task ASourceThatDoesNotAnswerInTimeIsCancelledAndCountsAsUnavailable()
    {
        var never = _script.Hold();

        var waiting = _roles.RolesOfAsync(Ada, Token).AsTask();
        var token = await _script.CalledAsync();
        _clock.Advance(Caching.SourceTimeout);

        await Assert.ThrowsAsync<PersonRolesUnavailableException>(() => waiting);
        Assert.True(token.IsCancellationRequested);
        Assert.False(never.Task.IsCompleted);
    }

    [Fact]
    public async Task AnExceptionThatIsNotAFailureReachesTheRequestAndIsNotKept()
    {
        _script.Throw(new InvalidOperationException("A bug in the source"));

        await Assert.ThrowsAsync<InvalidOperationException>(RolesOfAdaAsync);
        _script.Answer(Admin);
        Assert.Equal([Admin], await RolesOfAdaAsync());
    }

    [Fact]
    public async Task PastTheThresholdPeopleWithNeitherFreshNorRecentRolesAreForgotten()
    {
        _script.Answer(Reader);
        for (var person = 0; person <= CachedPersonRoles<ScriptedRoles>.PruneThreshold; person++)
        {
            await _roles.RolesOfAsync($"person-{person}", Token);
        }

        _clock.Advance(Caching.LastKnownLimit + TimeSpan.FromSeconds(1));
        Assert.Equal(CachedPersonRoles<ScriptedRoles>.PruneThreshold + 1, _roles.Kept);
        await RolesOfAdaAsync();

        Assert.Equal(1, _roles.Kept);
    }

    [Fact]
    public void ADurationThatIsNotPositiveOrALimitShorterThanTheFreshTimeIsRefused()
    {
        var builder = WebApplication.CreateSlimBuilder();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => builder.AddPersonRoles<ScriptedRoles>(new PersonRolesCaching { RefreshWait = TimeSpan.Zero }));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => builder.AddPersonRoles<ScriptedRoles>(new PersonRolesCaching { LastKnownLimit = TimeSpan.FromSeconds(10) }));
    }

    [Fact]
    public async Task ASiteWithCachedRolesGivesThemAsClaimsAndAnswers503WithTheRetryAfterWhenNoneAreKnown()
    {
        await using var site = new ApiSite(new ApiSiteOptions
        {
            Map = api => api.MapGet("admin", () => "secrets").RequireRole(Admin),
            Register = builder =>
            {
                builder.Services.AddSingleton(_script);
                builder.AddPersonRoles<ScriptedRoles>(Caching);
            },
        });
        await site.StartAsync(Token);
        _script.Answer(Admin);
        using var admitted = await site.ClientSignedInAs(key: Ada).GetAsync("/api/admin", Token);
        _script.Unavailable();

        using var refused = await site.ClientSignedInAs(key: "bob").GetAsync("/api/admin", Token);

        Assert.Equal(HttpStatusCode.OK, admitted.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
        Assert.Equal(Caching.RetryAfter, refused.Headers.RetryAfter?.Delta);
    }

    [Fact]
    public async Task ASourceSlowerThanTheFreshTimeHasItsAnswerKeptRatherThanReplacedByANewCall()
    {
        // A source that takes 1.5 s to answer roles that stay fresh for 1 s, asked every half second.
        var slow = new PersonRolesCaching
        {
            FreshFor = TimeSpan.FromSeconds(1),
            RefreshWait = TimeSpan.FromMilliseconds(250),
            LastKnownLimit = TimeSpan.FromSeconds(3),
            SourceTimeout = TimeSpan.FromSeconds(5),
        };
        var roles = Cache(slow);
        _script.Answer(Admin);
        await roles.RolesOfAsync(Ada, Token);
        _clock.Advance(slow.FreshFor);
        var late = _script.Hold();
        var first = roles.RolesOfAsync(Ada, Token).AsTask();
        await _script.CalledAsync();
        _clock.Advance(slow.RefreshWait);
        Assert.Equal([Admin], await first);

        for (var tick = 0; tick < 2; tick++)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(500) - slow.RefreshWait);
            var waiting = roles.RolesOfAsync(Ada, Token).AsTask();
            _clock.Advance(slow.RefreshWait);
            Assert.Equal([Admin], await waiting);
        }

        late.SetResult([Reader]);
        Assert.Equal([Reader], await roles.RolesOfAsync(Ada, Token));
        Assert.Equal(2, _script.Asked);

        // Kept, so it serves past where the first answer's limit would have ended.
        _script.Unavailable();
        _clock.Advance(slow.LastKnownLimit - TimeSpan.FromMilliseconds(500));
        Assert.Equal([Reader], await roles.RolesOfAsync(Ada, Token));
    }

    [Fact]
    public async Task PruningLeavesAPersonWhoseCallIsStillUnderWay()
    {
        var patient = Caching with { SourceTimeout = Caching.LastKnownLimit * 2 };
        var roles = Cache(patient);
        _script.Answer(Reader);
        for (var person = 0; person < CachedPersonRoles<ScriptedRoles>.PruneThreshold; person++)
        {
            await roles.RolesOfAsync($"person-{person}", Token);
        }

        var late = _script.Hold();
        var waiting = roles.RolesOfAsync(Ada, Token).AsTask();
        await _script.CalledAsync();
        _script.Answer(Reader);
        _clock.Advance(patient.LastKnownLimit + TimeSpan.FromSeconds(1));

        await roles.RolesOfAsync("bob", Token);

        Assert.Equal(2, roles.Kept);
        late.SetResult([Admin]);
        Assert.Equal([Admin], await waiting);
    }

    private CachedPersonRoles<ScriptedRoles> Cache(PersonRolesCaching caching) =>
        new(_services.GetRequiredService<IServiceScopeFactory>(), _clock, caching, NullLogger<CachedPersonRoles<ScriptedRoles>>.Instance);

    private async Task<IReadOnlyCollection<string>> RolesOfAdaAsync() => await _roles.RolesOfAsync(Ada, Token);

    internal sealed class ScriptedRoles : IPersonRoles
    {
        private readonly RolesScript _script;

        public ScriptedRoles(RolesScript script)
        {
            _script = script;
        }

        public ValueTask<IReadOnlyCollection<string>> RolesOfAsync(string person, CancellationToken cancellationToken) =>
            new(_script.AskAsync(cancellationToken));
    }

    // What the source answers next, as a remote source would: at once, late, never, or with a failure.
    internal sealed class RolesScript
    {
        private readonly Channel<CancellationToken> _calls = Channel.CreateUnbounded<CancellationToken>();
        private readonly Lock _gate = new();
        private Func<Task<IReadOnlyCollection<string>>> _next = () => Task.FromResult<IReadOnlyCollection<string>>([]);
        private int _asked;

        public int Asked => Volatile.Read(ref _asked);

        public void Answer(params string[] roles) => Set(() => Task.FromResult<IReadOnlyCollection<string>>(roles));

        public TaskCompletionSource<IReadOnlyCollection<string>> Hold()
        {
            var answer = new TaskCompletionSource<IReadOnlyCollection<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
            Set(() => answer.Task);
            return answer;
        }

        public void Unavailable() => Set(() => Task.FromException<IReadOnlyCollection<string>>(new PersonRolesUnavailableException()));

        public void Throw(Exception exception) => Set(() => Task.FromException<IReadOnlyCollection<string>>(exception));

        /// <summary>Waits for the source's next call and returns the token it was given.</summary>
        public async Task<CancellationToken> CalledAsync() => await _calls.Reader.ReadAsync(TestContext.Current.CancellationToken);

        public Task<IReadOnlyCollection<string>> AskAsync(CancellationToken cancellationToken)
        {
            Func<Task<IReadOnlyCollection<string>>> next;
            lock (_gate)
            {
                next = _next;
            }

            Interlocked.Increment(ref _asked);
            _calls.Writer.TryWrite(cancellationToken);
            return next();
        }

        private void Set(Func<Task<IReadOnlyCollection<string>>> next)
        {
            lock (_gate)
            {
                _next = next;
            }

            // Calls made before, whose tests awaited them, are not the call CalledAsync waits for.
            while (_calls.Reader.TryRead(out _))
            {
            }
        }
    }
}
