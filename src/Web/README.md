# Meadowlark.Foundation.Web

What every web API that serves its own client shares. The steps are in `Meadowlark.Foundation.Web`; registration is in
`Meadowlark.Foundation.Web.DependencyInjection`.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddWebDefaults();
var app = builder.Build();

app.UseTransportSecurity();
app.UseSecurityHeaders(SecurityHeaders.SameOriginPolicy);
app.UseCrossSiteProtection();
app.UseClientFiles();
app.UseRouting();
// sign-in, authorization, the API's endpoints
app.MapClientPages("api");
```

- **Forwarded headers.** Only listed proxies may say how a request reached them: `ForwardedHeaders:KnownProxies`,
  `KnownNetworks` (such as `ForwardedHeaders__KnownNetworks__0=10.0.0.0/8`) and `ForwardLimit`, the number of proxies in
  front of the API. A mistyped entry stops the start. Headers from an unlisted proxy are ignored, and its address is
  logged once as a warning. When `ASPNETCORE_FORWARDEDHEADERS_ENABLED` is set, ASP.NET reads them itself, with the same
  options.
- **HTTPS only.** Outside development, browsers are told to use HTTPS for a year and every cookie is Secure.
  `Hsts:IncludeSubDomains=true` covers subdomains too; set it only on a domain of your own.
- **Cross-site requests.** A request that changes something is refused with 403 when the browser's `Sec-Fetch-Site` says
  it came from anywhere but the site's own pages, which SameSite cookies alone do not stop for a sibling subdomain.
- **Security headers.** Every answer, an error's included, carries the given content security policy and headers that
  forbid MIME sniffing, framing and device access. `SecurityHeaders.SameOriginPolicy` allows only the site itself.
- **The client.** The client's build in `wwwroot` is served compressed. A file whose name holds a content hash, such as
  `main-RWNBKTSF.js`, may be kept for a year; the pages are checked again on each use. Any other path is a page: the
  prerendered `privacy/index.html` for `/privacy`, else `index.csr.html` or `index.html`. A missing file or API route is
  a 404, never a page.
