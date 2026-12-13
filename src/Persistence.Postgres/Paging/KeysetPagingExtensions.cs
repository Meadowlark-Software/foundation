using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Paging;

/// <summary>Reads a query a page at a time, by where the last page ended rather than how many rows came before it.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class KeysetPagingExtensions
{
    private static readonly Expression Functions = Expression.Property(null, typeof(EF), nameof(EF.Functions));

    /// <summary>
    /// The page of <paramref name="query"/>, in <paramref name="order"/>, that <paramref name="request"/> asks for, or null
    /// when its cursor was not written for this order, which <see cref="PageAnswerExtensions"/> answers as a bad request.
    /// Each page costs the same however deep it is, and rows added or removed between pages neither repeat nor skip the rest.
    /// </summary>
    public static async Task<Page<T>?> ToPageAsync<T, TSort, TKey>(
        this IQueryable<T> query,
        KeysetOrder<T, TSort, TKey> order,
        PageRequest request,
        CancellationToken cancellationToken)
    {
        if (request.After is not null)
        {
            var after = KeysetCursor<TSort, TKey>.Read(request.After, order.Name);
            if (after is null)
            {
                return null;
            }

            query = query.Where(Beyond(order, after));
        }

        var ordered = order.Descending
            ? query.OrderByDescending(order.SortKey).ThenByDescending(order.UniqueKey)
            : query.OrderBy(order.SortKey).ThenBy(order.UniqueKey);

        // One more than the page holds, to learn whether another page follows without counting.
        List<T> rows;
        try
        {
            rows = await ordered.Take(request.Rows + 1).ToListAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidCastException exception) when (request.After is not null && exception.InnerException is ArgumentException)
        {
            // Npgsql refuses to send a DateTime whose Kind does not fit its column, such as one a cursor changed by hand
            // gives no zone. Only the column says which fits, so the cursor cannot be checked before.
            return null;
        }

        if (rows.Count <= request.Rows)
        {
            return new Page<T>(rows, null);
        }

        rows.RemoveAt(rows.Count - 1);
        var last = rows[^1];
        var next = new KeysetCursor<TSort, TKey>(order.Name, order.SortKey.Compile()(last), order.UniqueKey.Compile()(last));
        return new Page<T>(rows, next.Write());
    }

    /// <summary>
    /// <c>(sort, key) &gt; (@sort, @key)</c>, or <c>&lt;</c> when descending: a Postgres row comparison, which an index on
    /// the two keys answers directly. The cursor's values are read from an object, so EF passes them as parameters.
    /// </summary>
    private static Expression<Func<T, bool>> Beyond<T, TSort, TKey>(KeysetOrder<T, TSort, TKey> order, KeysetCursor<TSort, TKey> after)
    {
        var row = Expression.Parameter(typeof(T), "row");
        var rowKeys = Tuple(
            new ParameterReplacer(order.SortKey.Parameters[0], row).Visit(order.SortKey.Body),
            new ParameterReplacer(order.UniqueKey.Parameters[0], row).Visit(order.UniqueKey.Body));
        var holder = Expression.Constant(after);
        var cursorKeys = Tuple(
            Expression.Property(holder, nameof(KeysetCursor<TSort, TKey>.Sort)),
            Expression.Property(holder, nameof(KeysetCursor<TSort, TKey>.Key)));

        var comparison = order.Descending ? nameof(NpgsqlDbFunctionsExtensions.LessThan) : nameof(NpgsqlDbFunctionsExtensions.GreaterThan);
        var method = typeof(NpgsqlDbFunctionsExtensions).GetMethod(comparison, [typeof(DbFunctions), typeof(ITuple), typeof(ITuple)])
            ?? throw new InvalidOperationException($"Npgsql has no {comparison} for row values.");
        return Expression.Lambda<Func<T, bool>>(Expression.Call(method, Functions, rowKeys, cursorKeys), row);
    }

    private static UnaryExpression Tuple(Expression first, Expression second)
    {
        var type = typeof(ValueTuple<,>).MakeGenericType(first.Type, second.Type);
        var constructor = type.GetConstructor([first.Type, second.Type])
            ?? throw new InvalidOperationException($"{type} has no constructor of its two items.");
        return Expression.Convert(Expression.New(constructor, first, second), typeof(ITuple));
    }

    /// <summary>Puts one lambda's body onto another's parameter, so two key selectors read the same row.</summary>
    private sealed class ParameterReplacer : ExpressionVisitor
    {
        private readonly ParameterExpression _from;
        private readonly ParameterExpression _to;

        public ParameterReplacer(ParameterExpression from, ParameterExpression to)
        {
            _from = from;
            _to = to;
        }

        protected override Expression VisitParameter(ParameterExpression node) => node == _from ? _to : node;
    }
}
