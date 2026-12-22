namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Represents how <c>AddPersonRoles</c> caches the roles from an <see cref="IPersonRoles"/>, for a source that costs more
/// than a one-row read, such as another process.
/// </summary>
/// <remarks>
/// <para>
/// An answer is used for <see cref="FreshFor"/> from when it comes. After that, the next request for the person asks
/// the source again, and requests that ask while that call is under way share it, even past <see cref="FreshFor"/>. A
/// request whose person has roles known within <see cref="LastKnownLimit"/> waits up to <see cref="RefreshWait"/> for
/// the new answer and otherwise uses those roles; a request with none waits for the answer. A source that throws
/// <see cref="PersonRolesUnavailableException"/> or does not answer within <see cref="SourceTimeout"/> leaves the roles
/// known as they were, and a request with no recent roles is then answered 503 with <see cref="RetryAfter"/>. A failed
/// answer is not kept, so the next request asks again.
/// </para>
/// <para>
/// A revoked role therefore stops applying within <see cref="FreshFor"/> while the source answers promptly, and within
/// <see cref="LastKnownLimit"/> at worst. Each process keeps its own roles, in memory.
/// </para>
/// </remarks>
public sealed record PersonRolesCaching
{
    /// <summary>Gets how long an answer is used without asking the source again. The default is 30 seconds.</summary>
    public TimeSpan FreshFor { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets how long a request that has recent roles waits for a new answer before using them. The default is 1 second.
    /// </summary>
    public TimeSpan RefreshWait { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Gets the age past which the roles last known are no longer used while a new answer is awaited or has failed. The
    /// default is 5 minutes.
    /// </summary>
    /// <remarks>It must be at least <see cref="FreshFor"/>.</remarks>
    public TimeSpan LastKnownLimit { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Gets how long the source has to answer before its call is canceled and counted as failed. The default is 5
    /// seconds.
    /// </summary>
    public TimeSpan SourceTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Gets how long the client is told to wait when a request is answered 503 because no recent roles are known. The
    /// default is 5 seconds.
    /// </summary>
    public TimeSpan RetryAfter { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Throws when a duration is not positive or <see cref="LastKnownLimit"/> is shorter than <see cref="FreshFor"/>.</summary>
    internal void Check()
    {
        foreach (var (duration, name) in new[]
                 {
                     (FreshFor, nameof(FreshFor)), (RefreshWait, nameof(RefreshWait)), (LastKnownLimit, nameof(LastKnownLimit)),
                     (SourceTimeout, nameof(SourceTimeout)), (RetryAfter, nameof(RetryAfter)),
                 })
        {
            if (duration <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException("caching", duration, $"PersonRolesCaching.{name} must be positive; it is {duration}.");
            }
        }

        if (LastKnownLimit < FreshFor)
        {
            throw new ArgumentOutOfRangeException(
                "caching",
                LastKnownLimit,
                $"PersonRolesCaching.LastKnownLimit must be at least FreshFor, {FreshFor}; it is {LastKnownLimit}.");
        }
    }
}
