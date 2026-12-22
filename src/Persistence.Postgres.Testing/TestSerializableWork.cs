using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Persistence.Postgres.Testing;

// Static because it holds one instance that keeps no state, for every test.

/// <summary>Provides the <see cref="ISerializableWork"/> that <c>AddPostgresServices</c> registers, for a store a test builds by hand.</summary>
public static class TestSerializableWork
{
    /// <summary>Gets the serializable work, retrying with <see cref="CollisionRetrySettings"/>' defaults on the system clock.</summary>
    /// <remarks>It is the production implementation, not a fake, so a test sees the transactions and retries production does.</remarks>
    public static ISerializableWork Instance { get; } =
        new ServiceCollection().AddPostgresServices().BuildServiceProvider().GetRequiredService<ISerializableWork>();
}
