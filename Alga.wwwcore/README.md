# Alga.wwwcore 7.0.1

A .NET 10 library for ASP.NET Core web applications: page and module discovery,
SEO/JSON-LD HTML generation, versioned JS/CSS bundles, PWA manifest and
service-worker generation, Telegram Mini App helpers and AOT-friendly JSON.

**One NuGet package:** Alga.wwwcore. NUglify 1.24.1 is compiled into the
library from source; no separate minifier package or runtime DLL is required.
Native AOT is configured on the executable. See the verification steps below.

Version 7.0.1 introduces synchronized JS/CSS cache versions and safe stylesheet
bundling. A nullable Yandex Market category ID is no longer dereferenced;
missing category IDs are omitted.

## Installation

```bash
dotnet add package Alga.wwwcore --version 7.0.1
```

The command assumes version 7.0.1 has been published to your configured feed.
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

### Synchronized page assets (bundle format v3)

Production normally serves one combined JavaScript file and one combined CSS
file per page, with the same SHA-256 version in both filenames. The version
covers the ordered JS and CSS source files (including their paths and contents)
and the minifier cache key. Changing either type, adding/removing a module or
changing the module order generates a new pair only for affected pages. Existing
matching bundles are reused; minification is not performed per HTTP request.

CSS keeps the declared module order followed by page styles. Relative resource
URLs in ordinary CSS, including fonts and image-set(), are rebased to the path
under wwwroot; absolute URLs, data URLs and local fragments are left unchanged.
Stylesheets that cannot safely be concatenated (e.g. @import, @namespace,
@charset or unsupported escaped URL syntax) remain separate in their original
directories, and adjacent compatible sheets are still combined in cascade order.
Their filenames are derived from the same page version. Relative URL tokens
stored in CSS custom properties may resolve at the consumer's location: such
pages retain separate stylesheets to preserve directory semantics. Prefer
wwwroot-relative or absolute URLs in custom properties, particularly for
advanced token substitution and imported stylesheets.

When an ordinary generated pair already exists, its matching filenames are
reused before concatenation/rebasing. Source hashes are still checked.

Debug mode continues to serve original files. Changes to source assets are
picked up on the next initialization or build; no per-request file watching is
performed. Re-run AssetTool for strict prebuilt deployment. Old generated files
are retained for browser/CDN caches and in-flight deployments. A JS-only change
also versions the CSS, so the browser may download the unchanged CSS once.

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

## Prepare assets before deployment

Use the built-in API:

```csharp
var report = AssetCompiler.Prepare("/path/to/wwwroot", "MoonaShop",
    failOnMinificationError: true);
```

Or the included source-only console tool (not a separate NuGet package):

```bash
dotnet run --project Alga.wwwcore.AssetTool/Alga.wwwcore.AssetTool.csproj -c Release -- --wwwroot /path/to/wwwroot --scope MoonaShop --strict
```

Deploy the sources, schemes and all prebuilt versioned assets; the runtime
still generates its app.js, manifest and service worker where necessary.
Use a writable wwwroot for this initialization.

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
