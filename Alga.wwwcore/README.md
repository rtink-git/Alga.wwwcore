# Alga.wwwcore 7.1.0

A .NET 10 library for ASP.NET Core web applications: page and module discovery,
SEO/JSON-LD HTML generation, versioned JS/CSS bundles, PWA manifest and
service-worker generation, Telegram Mini App helpers and AOT-friendly JSON.

**One NuGet package:** Alga.wwwcore. NUglify 1.24.1 is compiled into the
library from source; no separate minifier package or runtime DLL is required.
Native AOT is configured on the executable. See the verification steps below.

Version 7.1.0 retains the shared JavaScript/CSS page generation, improves
stylesheet isolation and early resource discovery, adds a direct UTF-8 JSON
path, and automatically precompresses versioned page assets at production
Root initialization. See UPGRADE-7.0.md and RELEASE-7.1.0-RU.md.

## Installation

```bash
dotnet add package Alga.wwwcore --version 7.1.0
```

The command assumes version 7.1.0 has been published to your configured feed.
For a local package, build/pack this source (see Release). No package has
been automatically published by this source archive.

The application must target net10.0. Keep one Root instance per application
and scope, not one per HTTP request.

## Project structure

Example:

```text
wwwroot/
  MoonaShop/
    Pages/
      Home/
        scheme.json
        script.js
        style.css
    Modules/
      Header/
        script.js
        style.css
        content/
```

`Pages/Home/scheme.json`:

```json
{"modules":["/MoonaShop/Modules/Header"]}
```

The page exposes a JavaScript function named after the page directory, e.g.
`export function HomeUIS() { /* initialize the page */ }`. Debug loads original
files; production generates content-addressed assets. Source files and scheme
files are needed at startup even when all assets are prebuilt.

## ASP.NET Core integration

```csharp
using Alga.wwwcore;

var builder = WebApplication.CreateSlimBuilder(args);
var settings = new ClientSettings
{
    WwwrootPath = builder.Environment.WebRootPath,
    WwwrootScope = "MoonaShop",
    BaseUrl = "https://moona.shop",
    Name = "MOONA",
    NameShort = "MOONA",
    Description = "Fashion and editorial collections"
};

var root = new Root(settings, builder.Environment.IsDevelopment());
builder.Services.AddSingleton(root);

var app = builder.Build();
app.UseStaticFiles();

app.MapGet("/", (RequestDelegate)(async context =>
{
    var seo = new SeoPageOptions
    {
        Title = "MOONA",
        Description = "Explore curated fashion collections.",
        Path = "/",
        Lang = "en"
    };
    context.Response.ContentType = "text/html; charset=utf-8";
    if (!root.TryWriteHtml(context.Response.BodyWriter,
            "/MoonaShop/Pages/Home", seo, null))
    {
        context.Response.StatusCode = 404;
        return;
    }
    await context.Response.BodyWriter.FlushAsync(context.RequestAborted);
}));
app.Run();
```

Configure response compression (Brotli/Gzip) and cache headers in the host
or reverse proxy if required; the library does not configure HTTP compression.
Versioned generated bundles can be cached immutably by filename. Original
sources and unversioned `app.js`, `serviceworker.js` and manifest should have
appropriate revalidation/cache policies. The generated service worker is not
a general offline cache.

## Built-in minification

By default production startup minifies JS/CSS only when a content-addressed
bundle is missing. Matching .min files from an earlier build are reused.
If the minifier reports errors, the unminified content is stored as .raw
with a diagnostic; it is not treated as successful minification.

### Coordinated page assets (bundle format v4)

Production normally serves one combined JavaScript file and one combined CSS
file per page. The shared SHA-256 generation covers ordered JS and CSS
source paths, contents and minifier cache key. Changes to either update both
URLs together. Format v4 accounts for the changed CSS preparation algorithm;
v3 bundles are replaced once and old assets remain available for existing tabs.

CSS preserves module order followed by page styles. Ordinary relative resource
URLs are rebased to paths from wwwroot; absolute URLs, data URLs and local
fragments are unchanged. Unsupported syntax and @import/@namespace/@charset
remain isolated if necessary. Relative URL tokens in custom properties or
uninspected imported variables can require all original stylesheet directories.
Ordinary CSS variables no longer automatically cause whole-page isolation
when a known at-rule requires isolation. Diagnostics explain the fallback.

Matching files are reused before concatenation. Known built-in minifier errors
are recorded using a non-sensitive marker and reused until their input/cache key
changes; strict builds retry and reject failures. Custom minifiers still retry.
Debug mode serves originals. No file scanning/minification occurs per request.

Early CSS preload and JS modulepreload are emitted immediately after the
document meta, without changing actual stylesheet cascade or script execution.
The small generated app bootstrap uses a content-versioned URL; the original
app.js is retained for compatibility, and serviceworker.js stays unversioned.

```csharp
using Alga.wwwcore.Helpers;

var js = MinificationHelper.JavaScript("function test ( a ) { return a + 1; }");
var css = MinificationHelper.Css(".example { color: red; }");
var html = MinificationHelper.Html("<div> Hello </div>");

if (js.Succeeded)
    Console.WriteLine(js.Code);
else
    Console.Error.WriteLine(js.Error);
```

HTML minification is opt-in; dynamic SEO HTML is not parsed/minified per request.
JS local symbol renaming is disabled to preserve compatibility with modules
and important JS license comments are retained. A custom implementation of
IAssetMinifier is optional, not another package.

Choose one production mode:

| Mode | Configuration |
| --- | --- |
| Automatic | Default settings: built-in minifier on cache miss |
| Prebuilt (fast production startup) | Prebuild, then RequirePrebuiltAssets=true |
| No built-in minification | MinifyAssets=false, no custom minifier |
| Custom | Set AssetMinifier and its matching AssetMinifierCacheKey; RequirePrebuiltAssets=false |

Already matching bundled assets can be reused in all modes. Strict prebuilt
mode requires a matching asset and accepts explicitly prebuilt raw fallback.
Use the tool's --strict option to reject parser errors during the build.

## Optional: prepare assets before deployment

Use the built-in API:

```csharp
var report = AssetCompiler.Prepare("/path/to/wwwroot", "MoonaShop",
    failOnMinificationError: true);
```

Or the included source-only console tool (not a separate NuGet package):

```bash
dotnet run --project Alga.wwwcore.AssetTool/Alga.wwwcore.AssetTool.csproj -c Release -- --wwwroot /path/to/wwwroot --scope MoonaShop --strict
```

Deploy the sources, schemes and all generated versioned assets (including
compression sidecars); the runtime still generates its app bootstrap, manifest
and service worker. Use a writable wwwroot for this initialization.

## Automatic production compression

No new ClientSettings or build command is needed. During production Root
initialization, after bundling and minification, the library automatically
creates smaller .br/.gz sidecars and .zst if the official zstd CLI is available.
Existing sidecars for the selected immutable bundle filenames are reused.
The same pipeline is used by optional AssetTool prebuilds. Even strict prebuilt
mode creates missing sidecars; debug mode neither bundles nor compresses.
Files below 512 bytes and encodings no smaller than their source are skipped.
Keep wwwroot writable at initialization, and persist generated assets between
deployments/restarts if you want to reuse them.

On Ubuntu (on the machine/container running the application):
`sudo apt install zstd`. On macOS: `brew install zstd`.
.NET 10 provides Brotli/Gzip; Zstandard uses the installed CLI at startup,
not at request time. No extra NuGet dependency. If the CLI is absent, the
library logs a warning and continues with Brotli/Gzip and original assets.
Zstandard runs with one thread for I/O and compression, level 6. Shared
module paths, existence checks and source hashes are cached within the
initialization, not globally. The startup log reports bundling and compression
elapsed time separately, with counts of created/reused/skipped sidecars.
The application still needs a correctly configured HTTP server/proxy to serve
these files.
Caddy's `file_server { precompressed zstd br gzip }` can serve these sidecars
when Caddy directly serves the public versioned static files from the same
wwwroot. Reverse proxying alone does not automatically use them.
See RELEASE-7.1.0-RU.md for deployment details, including the two-Caddy Docker setup.

### Direct UTF-8 page models

Existing WriteHtml/TryWriteHtml with string JSON still work. For high-traffic
endpoints using source-generated JSON metadata:

```csharp
var json = JsonSerializer.SerializeToUtf8Bytes(model, MyJsonContext.Default.MyModel);
root.TryWriteHtmlUtf8(context.Response.BodyWriter, path, seo, json);
await context.Response.BodyWriter.FlushAsync(context.RequestAborted);
```

Use your own generated context/model. JsonBuilder.ToUtf8Json() also returns
compact UTF-8. Pass valid JSON, never raw user-provided markup; literal '<' is
escaped in both JSON paths. UTF-16 legacy input is transcoded in bounded
chunks. Existing string and DOM APIs remain unchanged.

## Native AOT

Set in the executable project (for example MoonaShopApi.csproj):

```xml
<PropertyGroup>
  <TargetFramework>net10.0</TargetFramework>
  <PublishAot>true</PublishAot>
  <OptimizationPreference>Speed</OptimizationPreference>
  <JsonSerializerIsReflectionEnabledByDefault>false</JsonSerializerIsReflectionEnabledByDefault>
</PropertyGroup>
```

Register source-generated JSON metadata for your custom DTOs. See
[UPGRADE-7.0.md](UPGRADE-7.0.md) for JsonBuilder usage and migration. All
application dependencies, routes and DI must separately support AOT.

On a compatible build host with .NET 10 SDK and the Native AOT toolchain:

```bash
dotnet publish MoonaShopApi.csproj -c Release -r linux-x64
```

For fast startup, prebuild assets before deploying and set
`RequirePrebuiltAssets = true`. Native AOT checks cover built-in minification
as well as HTML and JSON; do not assume AOT works until the checks pass.

## Release and verification

Open `Alga.wwwcore-7.sln` at archive root for all projects. From archive root:

```bash
dotnet build Alga.wwwcore/wwwcore.csproj -c Release
dotnet run --project Alga.wwwcore.Tests -c Release
bash check-aot.sh
```

Only after successful native publication, runtime tests and analyser checks:

```bash
dotnet pack Alga.wwwcore/wwwcore.csproj -c Release -p:AlgaVerifiedAot=true
```

Only the core is packable; tools, tests and benchmarks remain source projects.
See [third-party notices](THIRD-PARTY-NOTICES.md) and
[version provenance](ThirdParty/NUglify/UPSTREAM.md).

For upgrading NUglify: obtain the official tagged source ZIP, review the
release/commit and run the included `tools/vendor-nuglify.py` from the archive
root with its documented arguments. Review diffs, resource mappings, license
notices and helper settings, then run all checks before repacking.

For benchmark and migration advice, see [UPGRADE-7.0.md](UPGRADE-7.0.md).
