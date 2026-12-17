namespace Meadowlark.Foundation.Web;

/// <summary>
/// Represents whether ASP.NET reads the forwarded headers itself because <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> is set.
/// </summary>
internal sealed record ForwardedHeadersReading(bool ByAspNet);
