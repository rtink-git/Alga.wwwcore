# Alga.wwwcore 7.1.0 — Native AOT and coordinated cached assets

## What changed

7.1.0 builds on 7.0.1 and introduces a shared page fingerprint (format v4), early resource hints, UTF-8 JSON output and automatic startup compression. The Root(ClientSettings, bool), WriteHtml and TryWriteHtml entry points are preserved. The core targets net10.0 and has no external NuGet dependency. NUglify 1.24.1 sources compile directly into the core. No optional adapter package is needed. Alga.wwwcore.AssetTool is a source-only build-time executable which calls the public AssetCompiler API.

The upstream release targets .NET 10 with IsAotCompatible enabled; our relocated source and embedded resources must still be verified by the supplied AOT regression runner. Source-generated metadata replaces JSON reflection, including Telegram DTO parsing. JsonBuilder writes directly to Utf8JsonWriter and supports explicit JsonTypeInfo for custom DTOs. JavaScript literals use JsonEncodedText with the default safe encoder.

The core enables AOT, trim and single-file analyzers. The IsAotCompatible metadata can be set after verification with the AlgaVerifiedAot MSBuild property. The final executable, not the class library, sets PublishAot. An untested library is not asserted to be fully compatible merely by setting a flag.

## Recommended MOONA production deployment

### 1. Prepare JS/CSS on the build machine

Run before publishing, with the exact wwwroot and scope used by MoonaShopApi (the following scope is an example):

```bash
dotnet run --project Alga.wwwcore.AssetTool/Alga.wwwcore.AssetTool.csproj -c Release -- --wwwroot /path/to/MoonaShopApi/wwwroot --scope MoonaShop
```

Use --strict to fail the build if NUglify reports any minification error instead of emitting a raw fallback. Production deployment must include source files, scheme.json files and all generated versioned bundles. The runtime validates source fingerprints to prevent stale bundles and still scans current schemes. AssetTool does not write the app's manifest or app.js/serviceworker.js; those remain the responsibility of Root, and the production wwwroot must be writable when they need updating.

The filename pattern remains script.<64 hex>.min.js, style.<64 hex>.min.css or .raw.js/.raw.css. Bundle-v4 keeps the shared generation from the ordered JS and CSS source hashes. A change in either resource updates both filenames together. Existing v3 bundles are replaced once, and old files remain. Run AssetTool again only if using strict prebuilt deployment. Normal production Root initialization automatically creates smaller .br/.gz sidecars and .zst when the zstd CLI is installed; existing sidecars are reused. See README.md and RELEASE-7.1.0-RU.md.

### 2. Configure the AOT application

```csharp
var settings = new Alga.wwwcore.ClientSettings
{
    WwwrootPath = builder.Environment.WebRootPath,
    WwwrootScope = "MoonaShop",
    BaseUrl = "https://moona.shop",
    Name = "MOONA",
    NameShort = "MOONA",
    Description = "MOONA",
    RequirePrebuiltAssets = true
};

builder.Services.AddSingleton(new Alga.wwwcore.Root(settings, builder.Environment.IsDevelopment()));
```

The default expected cache key is AssetMinification.DefaultCacheKey and matches the built-in NUglify minifier. Setting RequirePrebuiltAssets=true makes a missing matching production asset fail startup instead of generating raw output on the server. Explicitly prebuilt raw fallback assets are accepted; use --strict in CI when you require fully minified output. In debug mode originals are used as before and this strict production check is not applied.

If RequirePrebuiltAssets=false (the default), the built-in minifier is used on cache misses. Set MinifyAssets=false to skip the built-in minifier; matching assets are still reused, and missing bundles are emitted raw. Changing the minifier version/settings changes the content fingerprint.

### 3. Publish MoonaShopApi as Native AOT

Add to MoonaShopApi.csproj, not wwwcore.csproj:

```xml
<PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <PublishAot>true</PublishAot>
    <OptimizationPreference>Speed</OptimizationPreference>
    <JsonSerializerIsReflectionEnabledByDefault>false</JsonSerializerIsReflectionEnabledByDefault>
</PropertyGroup>
```

For Linux x64, build on Linux with .NET 10 SDK, compatible Native AOT toolchain (clang, native linker and required native development libraries), and all dependencies available:

```bash
dotnet publish MoonaShopApi.csproj -c Release -r linux-x64
```

For Apple Silicon use osx-arm64; for Intel Mac use osx-x64; use the executable's actual RID and a suitable build host. Native AOT does not produce a portable managed DLL. Do not assume macOS can publish a Linux binary without a Linux build environment. InvariantGlobalization is deliberately not enabled, because MOONA uses languages, culture and currency formatting.

AOT of MoonaShopApi still requires reviewing every endpoint, DTO, DI registration, reflection-based DIWarm/discovery mechanism, third-party dependency, storage/payment SDK and any MVC usage. Register app JSON contexts explicitly. The complete MoonaShopApi source/real wwwroot was not in the library archive.

## Built-in and custom minification

Startup minification now works by default in the same core package, including a Native AOT application once verified. No additional reference is needed. The previous optional adapter type is available from the same assembly for explicit selection:

```csharp
settings.AssetMinifier = Alga.wwwcore.Minification.NUglifyAssetMinifier.Instance;
// Keep RequirePrebuiltAssets=false for runtime minification.
```

For fastest startup use the prebuild workflow. To supply a custom minifier, set AssetMinifier and its matching AssetMinifierCacheKey. Do not combine a custom minifier with RequirePrebuiltAssets. Change the cache key when the minifier code/settings change. NUglify 1.24.1 and the updated important-comment policy use a new default cache key, so old output files are not silently reused.

HTML minification is available through MinificationHelper.Html, but is never done on every generated response. Preserve the existing versioned-asset cache regex (64 hex characters and .min/.raw). The 6.1 migration rules for NoStore, PWA scope and old bundle retention still apply.

## JsonBuilder migration

Existing values made of strings, bools, numeric primitives, supported dates/Guid/URI, byte buffers, string-keyed IDictionary or IReadOnlyDictionary<string, object?> values, enumerable collections, JsonElement and JsonNode are supported. Direct ToJson and WriteTo no longer require a second DOM. BuildJsonObject still returns independent JSON nodes.

Arbitrary objects previously serialized by reflection are intentionally unsupported implicitly, even on JIT, to keep semantics consistent with Native AOT. Use an explicit source-generated contract:

```csharp
using System.Text.Json.Serialization;

var builder = new Alga.wwwcore.Helpers.JsonBuilder()
    .Add("title", "MOONA")
    .Add("price", 199.95m)
    .Add("product", new ProductDto("MOONA", 199.95m), ProductJsonContext.Default.ProductDto)
    .AddArrayFrom("products", products, ProductJsonContext.Default.ProductDto);

string json = builder.ToJson(indented: false);

public sealed record ProductDto(string Name, decimal Price);

[JsonSerializable(typeof(ProductDto))]
public partial class ProductJsonContext : JsonSerializerContext { }
```

In the sample, products is any IEnumerable<ProductDto>. For other dictionary types (including custom generic read-only dictionaries), non-string-key dictionaries or custom collection shapes, supply the source-generated type info for the whole value. Enums are written as underlying numeric values, as in the standard default serializer. For custom serialization, configure the metadata explicitly. Caller-supplied nodes must not themselves rely on reflection-based custom values.

Direct streaming when a Utf8JsonWriter already exists:

```csharp
builder.WriteTo(writer);
```

The caller flushes/disposes writer. JSON indentation is controlled by the writer or ToJson(bool). Existing JsonNode-returning API and SchemaOrgJsonBuilder fluent methods remain.

## Verification and release

The archive includes an AOT regression runner and an ASP.NET Core native smoke app, both referencing only the core library.

On a Linux or Mac build machine with .NET 10 SDK, native linker/toolchain, curl, and python3:

```bash
bash check-aot.sh
```

This checks the real vendored JS/CSS/HTML minifier and parser diagnostics in JIT with JSON reflection disabled, publishes/runs the same regression executable as Native AOT, publishes the ASP.NET Core Native AOT host, runs the build-time minifier on the published wwwroot, starts the strict prebuilt host, and requests /health, / and the resulting JS/CSS. /health asserts DynamicCodeSupported=false and ReflectionEnabled=false. The test does not claim the entire MOONA app is compatible.

Manual alternative (adjust RID and output executable extension for Windows):

```bash
dotnet build Alga.wwwcore/wwwcore.csproj -c Release
dotnet run --project Alga.wwwcore.Tests/Alga.wwwcore.Tests.csproj -c Release
dotnet publish Alga.wwwcore.Tests/Alga.wwwcore.Tests.csproj -c Release -r linux-x64 -p:PublishAot=true -o /tmp/alga-tests
/tmp/alga-tests/Alga.wwwcore.Tests --require-native
dotnet publish Alga.wwwcore.AotSmoke/Alga.wwwcore.AotSmoke.csproj -c Release -r linux-x64 -o /tmp/alga-smoke
dotnet run --project Alga.wwwcore.AssetTool/Alga.wwwcore.AssetTool.csproj -c Release -- --wwwroot /tmp/alga-smoke/wwwroot
ALGA_REQUIRE_PREBUILT=1 ASPNETCORE_URLS=http://127.0.0.1:5080 /tmp/alga-smoke/Alga.wwwcore.AotSmoke
```

After the verification completes successfully (including no unresolved trimming/AOT warnings), opt into the public AOT metadata when packaging:

```bash
dotnet pack Alga.wwwcore/wwwcore.csproj -c Release -p:AlgaVerifiedAot=true
```

No NuGet package is automatically published by this archive. Test AOT vs JIT with the included benchmark and then perform application-level load tests. The benchmark uses 12 synthetic pages sharing modules, the built-in minifier and precompression on first startup, and reuses existing assets thereafter. It reports sidecar size and a one-page change separately. Compare like-for-like workloads; changed minifier versions and settings affect cold-start timings. For a like-for-like startup test, prebuild both trees separately and run with unchanged generated files. Also compare actual HTTP p50/p95, CPU and process RSS on the same target host.

To measure the same HTML microbenchmark under Native AOT (same machine, source, configuration and prebuilt state):

```bash
dotnet run --project Alga.wwwcore.Benchmarks/Alga.wwwcore.Benchmarks.csproj -c Release
dotnet publish Alga.wwwcore.Benchmarks/Alga.wwwcore.Benchmarks.csproj -c Release -r linux-x64 -p:PublishAot=true -p:OptimizationPreference=Speed -o /tmp/alga-bench-native
/tmp/alga-bench-native/Alga.wwwcore.Benchmarks
```

The microbenchmark measures library startup (including static precompression) and in-memory HTML generation, not MoonaShopApi's database, image/CDN, HTTP compression, payment or API workloads. Treat the native smoke app and full user application as separate verification targets.
