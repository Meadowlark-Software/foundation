using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Persistence.Postgres.Testing;

// Static because it holds one instance that keeps no state, for every test.

/// <summary>Provides the <see cref="ISerializableWork"/> that <c>AddPostgresServices</c> registers, for a store a test builds by hand.</summary>
public static class TestSerializableWork
{
    /// <summary>Gets the serializable work, which retries with the default <see cref="CollisionRetrySettings"/> on the system clock.</summary>
    /// <remarks>It is the production implementation, not a fake, so tests run the same transactions and retries.</remarks>
    public static ISerializableWork Instance { get; } =
        new ServiceCollection().AddPostgresServices().BuildServiceProvider().GetRequiredService<ISerializableWork>();
}
