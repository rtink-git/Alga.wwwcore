> Historical migration guide for 6.1.0; see UPGRADE-7.0.md for current 7.1.0.

# Alga.wwwcore 6.1.0 — migration guide

The library still uses .NET 10 and NUglify 1.21.17. No new third-party packages. Register one Root per application/scope.

```csharp
builder.Services.AddSingleton<Alga.wwwcore.Root>(sp =>
{
    var env = sp.GetRequiredService<IWebHostEnvironment>();
    var settings = new Alga.wwwcore.ClientSettings
    {
        WwwrootPath = env.WebRootPath,
        WwwrootScope = "MoonaShop", // your actual wwwroot subdirectory
        BaseUrl = "https://moona.shop",
        Name = "MOONA",
        NameShort = "MOONA",
        Description = "MOONA"
    };
    return new Alga.wwwcore.Root(settings, env.IsDevelopment());
});
```

WwwrootPath is optional. If absent, the old working-directory/wwwroot convention remains. Keep your existing UIS name, SEO construction, and model JSON. Each directory named ShopPage exports ShopPageUIS from script.js. Scope-prefixed and scope-relative module paths now resolve consistently. Treat ClientSettings as initialization-time configuration; recreate Root on changes. Don't mutate a SEO DTO concurrently with rendering.

Existing WriteHtml calls remain valid; they do not flush or own the response PipeWriter and still silently return for missing pages. The new TryWriteHtml lets the application handle 404.

```csharp
httpContext.Response.ContentType = "text/html; charset=utf-8";

if (seo.NoStore)
    httpContext.Response.Headers.CacheControl = "no-store";

if (!www.TryWriteHtml(httpContext.Response.BodyWriter, uisName, seo, modelJson))
{
    httpContext.Response.StatusCode = StatusCodes.Status404NotFound;
    return;
}

await httpContext.Response.BodyWriter.FlushAsync(httpContext.RequestAborted);
```

NoStore is an HTTP response policy. The library receives only a PipeWriter and cannot set response headers. The endpoint or middleware must set the header and prevent caching personalized HTML. Robots/noindex does not imply no-store.

## Static files and cache headers — migration required

Assets now look like script.<64 lowercase hex characters>.min.js, style.<64 hex characters>.min.css or script.<64 hex characters>.raw.js. The fingerprint comes from ordered source content, file type, minifier version and bundle format version, not startup time. The same inputs reuse generated files; changed content generates a new URL even within the same minute. A raw suffix means NUglify reported errors and original concatenated content was used; it does not mean syntax was validated. Inspect startup warnings.

If the host has a regex matching only the old timestamp, update it to accept both formats:

```csharp
var versionedAsset = new Regex(
    @"\.(?:[0-9]{12}\.min|[0-9a-f]{64}\.(?:min|raw))\.(?:js|css)$",
    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
```

Suggested policies:
- Content-fingerprinted files: public, max-age=31536000, immutable.
- app.js, manifest.json, serviceworker.js: revalidate (e.g. no-cache), not immutable.
- Unversioned assets: choose expirations according to update lifecycle.
- HTML: endpoint-specific; private/personalized pages must not be shared.
- Let ASP.NET Core implement static-file conditional requests; don't manually rewrite 304 status/body in OnPrepareResponse.
- Configure Brotli/Gzip in the host or reverse proxy; the library writes uncompressed UTF-8.

No previous bundle generations or unrelated files matching broad app/manifest/serviceworker/min.js patterns are deleted. This avoids breaking older open tabs, concurrent processes, and unrelated files. Clean old generated versions during deployment after the rollback/cache window, not during a live Root startup. Preserve identical output files between restarts to benefit from startup reuse. The cache assumes generated files are not edited by hand.

## CSS and JavaScript

- Most pages retain one JS bundle and one CSS bundle, plus app.js in production.
- CSS with url(), image-set(), @import or @charset is conservatively emitted as individually versioned stylesheets when combining could move it or alter import ordering. This can mean more HTTP requests but prevents broken relative paths. Order is preserved.
- Classic module scripts are combined in scheme.json order with the page ES module as before. Arbitrary module-local relative ES imports, import.meta.url and independent ESM scopes are not a supported bundler model; consider a build-time ESM bundler if needed. Debug uses classic deferred scripts for modules, as before.
- Page script has modulepreload. MessagePack (when enabled) is deferred instead of parser-blocking. Custom inline code depending synchronously on MessagePack must run after the deferred script.
- JSON-LD/page model inputs must be valid JSON. Raw closing script tags are blocked without parsing/validating the whole JSON on every request.

## PWA and scope

With WwwrootScope = "MoonaShop", manifest.json, app.js and serviceworker.js are generated under wwwroot/MoonaShop/ and their URLs point there. Scope-relative icons/screenshots are included only if files exist. Default PWA start URL and manifest scope remain "/"; use PwaStartUrl/PwaScope to fit actual routes.

ServiceWorkerScope defaults to null, meaning the worker's directory. To make a worker under /MoonaShop/ control routes such as /uz/ru/, set ServiceWorkerScope = "/" and serve the worker with HTTP header Service-Worker-Allowed: /. The worker still has no fetch/cache handler, as in the original. CacheUrls and OfflinePageUrlPath are reserved properties and do not enable offline mode. Existing old root-level worker registrations are not automatically unregistered, especially important when apps share an origin.

## SEO / feeds

Canonical resolves against BaseUrl; explicit UrlCanonical takes precedence without mutating caller DTO. OG/Twitter URLs respect the canonical. TwitterSite sets twitter:site; other card metadata still renders. Language-only values such as ru no longer emit invented og:locale; locale values such as uz-UZ become uz_UZ. Icon192 is now used. Analytics noscript tags render within body.

New WriteXml(Stream, req) methods for merchant/local inventory/RSS/YML/Yandex events/sitemap let callers avoid an extra MemoryStream. These are synchronous XML writers and caller owns destination stream. Do not call directly on ASP.NET Core asynchronous-only response bodies; use a file/MemoryStream or buffered destination and CopyToAsync. MemoryStream-producing methods return open streams at position zero. RSS ImageLengthBytes gives a valid enclosure length; otherwise a media:content element is used. Dates are invariant; RSS dates convert to UTC. XML formatting, BOM/string result and order may differ. Validate feeds in downstream consumers.

Telegram: use IsValid(initData, botToken, TimeSpan.FromMinutes(5)) (choose a suitable session policy) before Parse. Original two-argument overload verifies signature without freshness for compatibility; replay/nonce and authorization remain application's responsibility.

## Checks

From extracted archive root, with .NET 10 SDK:

```bash
dotnet build Alga.wwwcore/wwwcore.csproj -c Release
dotnet run --project Alga.wwwcore.Tests/Alga.wwwcore.Tests.csproj -c Release
dotnet run --project Alga.wwwcore.Benchmarks/Alga.wwwcore.Benchmarks.csproj -c Release
node Alga.wwwcore.Tests/check-app-js.mjs
```

For comparison, unpack the original 6.0.16 separately and point the same benchmark project at its csproj:

```bash
dotnet run --project Alga.wwwcore.Benchmarks/Alga.wwwcore.Benchmarks.csproj -c Release -p:AlgaProject=/absolute/path/to/original/Alga.wwwcore/wwwcore.csproj
```

Compare Release runs on the same host, SDK, no debugger. Reports startup time, microseconds per HTML render, bytes allocated per render and output size. It isolates library HTML generation and asset initialization, not network, compression, database or frontend rendering. Use real MOONA wwwroot and HTTP load testing for end-to-end results.
