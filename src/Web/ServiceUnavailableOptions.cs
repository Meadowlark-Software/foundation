namespace Meadowlark.Foundation.Web;

/// <summary>Represents the exception types, besides <see cref="ServiceUnavailableException"/>, that are answered 503.</summary>
/// <remarks>Options rather than a record, so <see cref="ServiceUnavailableHandler"/> resolves without <c>AddWebDefaults</c>.</remarks>
internal sealed class ServiceUnavailableOptions
{
    public IReadOnlyList<Type> ExceptionTypes { get; set; } = [];
}
