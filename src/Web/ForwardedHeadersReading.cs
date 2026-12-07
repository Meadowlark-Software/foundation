namespace Meadowlark.Foundation.Web;

/// <summary>
/// Whether ASP.NET reads the forwarded headers itself, because <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> is set, read
/// once by <c>AddWebDefaults</c> for <c>UseTransportSecurity</c>.
/// </summary>
internal sealed record ForwardedHeadersReading(bool ByAspNet);
