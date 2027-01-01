namespace Meadowlark.Foundation.Http;

/// <summary>
/// Represents the time something can take, from when this is created. What takes longer fails as a request does, because a
/// caller cannot tell a cancellation that it did not ask for from its own.
/// </summary>
internal sealed class TimeLimit
{
    /// <summary>The key of the limit that a request has for its attempts and for reading its body.</summary>
    public static readonly HttpRequestOptionsKey<TimeLimit> OfRequest = new("Meadowlark.Foundation.Http.TimeLimit");

    private readonly TimeSpan _limit;
    private readonly TimeProvider _time;
    private readonly string _failure;
    private readonly long _started;

    public TimeLimit(TimeSpan limit, TimeProvider time, string failure)
    {
        _limit = limit;
        _time = time;
        _failure = failure;
        _started = time.GetTimestamp();
    }

    /// <summary>Runs <paramref name="work"/> with a token that is also canceled when the time has passed.</summary>
    /// <exception cref="HttpRequestException">The time passed before <paramref name="work"/> ended.</exception>
    public async ValueTask<T> RunAsync<T>(Func<CancellationToken, ValueTask<T>> work, CancellationToken cancellationToken)
    {
        using var passed = new CancellationTokenSource(Left > TimeSpan.Zero ? Left : TimeSpan.Zero, _time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(passed.Token, cancellationToken);
        try
        {
            return await work(either.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException canceled) when (passed.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new HttpRequestException(_failure, canceled);
        }
    }

    /// <summary>Checks the time before work that cannot be canceled.</summary>
    /// <exception cref="HttpRequestException">The time has passed.</exception>
    public void ThrowIfPassed()
    {
        if (Left <= TimeSpan.Zero)
        {
            throw new HttpRequestException(_failure);
        }
    }

    private TimeSpan Left => _limit - _time.GetElapsedTime(_started);
}
