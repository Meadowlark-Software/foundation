namespace Meadowlark.Foundation.Web;

/// <summary>The exception types, beside <see cref="ServiceUnavailableException"/>, that are answered 503.</summary>
/// <remarks>Options, not a record, so <see cref="ServiceUnavailableHandler"/> resolves without <c>AddWebDefaults</c>.</remarks>
internal sealed class ServiceUnavailableOptions
{
    public IReadOnlyList<Type> ExceptionTypes { get; set; } = [];
}
