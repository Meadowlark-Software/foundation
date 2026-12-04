# Meadowlark.Foundation.Web

What every web API that serves its own client shares. The steps are in `Meadowlark.Foundation.Web`; registration is in
`Meadowlark.Foundation.Web.DependencyInjection`.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddWebDefaults();
var app = builder.Build();

app.UseTransportSecurity();
app.UseSecurityHeaders(SecurityHeaders.SameOriginPolicy);
app.UseProblemAnswers();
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
- **Problem details.** Every error is answered as `application/problem+json`, with the request's `traceId` to find it
  in the logs. An exception no endpoint caught is logged and answered 500 without its message, or with a bad request's
  own status; an error status with no body, such as a 404 or the cross-site guard's 403, is given one. An expected
  failure is a value, not an exception, and its endpoint answers it with `Problems.Failed(409, "orderShipped")`, or
  `Problems.Invalid(("email", "taken"), ("items[0].name", "required"))` for a request with invalid fields. Both give
  codes rather than sentences, for the client to word in its own messages. A field is named by its path in the
  request's JSON; one named as in C#, such as `Items[0].Name` from a validator, is renamed to match.
- **The client.** The client's build in `wwwroot` is served compressed. A file whose name holds a content hash, such as
  `main-RWNBKTSF.js`, may be kept for a year; the pages are checked again on each use. Any other path is a page: the
  prerendered `privacy/index.html` for `/privacy`, else `index.csr.html` or `index.html`. A missing file or API route is
  a 404, never a page.
