namespace Meadowlark.Foundation.Persistence.Postgres;

// Static because it holds only a pure function.

/// <summary>Provides an adapter from work that returns nothing to work that returns a value.</summary>
internal static class WorkBody
{
    public static Func<CancellationToken, Task<bool>> Returning(Func<CancellationToken, Task> body) =>
        async token =>
        {
            await body(token);
            return true;
        };
}
