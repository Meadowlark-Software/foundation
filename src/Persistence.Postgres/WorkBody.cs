namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>Adapts work that returns nothing to the runners that take work returning a value.</summary>
// Static because it holds only a pure function.
internal static class WorkBody
{
    public static Func<CancellationToken, Task<bool>> Returning(Func<CancellationToken, Task> body) =>
        async token =>
        {
            await body(token);
            return true;
        };
}
