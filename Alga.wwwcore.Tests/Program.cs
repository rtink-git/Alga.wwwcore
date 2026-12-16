using Alga.wwwcore;
using Alga.wwwcore.Helpers;
using System.IO.Pipelines;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.Security.Cryptography;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Buffers;

Assert(!JsonSerializer.IsReflectionEnabledByDefault, "reflection-based JSON actually disabled");
if (args.Contains("--require-native"))
    Assert(!RuntimeFeature.IsDynamicCodeSupported, "test executable is Native AOT");

// Exercise the actual vendored JS/CSS/HTML minifier in JIT AND Native AOT.
// Error paths validate the vendored resource names (localized parser diagnostics).
var jsMin = MinificationHelper.JavaScript("/*! keep */ function sample ( value ) { return value + 1; }");
Assert(jsMin.Succeeded && jsMin.Code!.Contains("function sample") &&
       jsMin.Code.Contains("/*! keep */") && !jsMin.Code.Contains("value + 1"), "vendored JS minifier and license comments");
var cssMin = MinificationHelper.Css("/* remove */ .sample { color: black; margin: 0px; }");
Assert(cssMin.Succeeded && cssMin.Code!.Contains(".sample{") && !cssMin.Code.Contains("remove"), "vendored CSS minifier");
var htmlMin = MinificationHelper.Html("<div>  Hello   world  </div>");
Assert(htmlMin.Succeeded && htmlMin.Code!.Contains("Hello world"), "vendored HTML minifier");
var invalidJs = MinificationHelper.JavaScript("function {");
Assert(!invalidJs.Succeeded && !string.IsNullOrWhiteSpace(invalidJs.Error), "JS diagnostic resources");
var invalidCss = MinificationHelper.Css(".sample{color: \"unterminated");
Assert(!invalidCss.Succeeded && !string.IsNullOrWhiteSpace(invalidCss.Error), "CSS diagnostic resources");

var dir = Path.Combine(Path.GetTempPath(), "alga_tests_" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
try
{
    const string key = "/Moona/Pages/Home";
    void Put(string name, string text)
    {
        var path = Path.Combine(dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
    Put("Moona/Pages/Home/scheme.json", """
        {"modules":[" /Moona/Modules/Base/ ", "Modules\\Base", "/Moona/Modules/Base/script.js", "Modules/CssOnly/style.css"]}
        """);
    Put("Moona/Pages/Home/script.js", "export function HomeUIS(){ window.result = Example.value; }");
    Put("Moona/Pages/Home/style.css", ".page{ color: black; }" +
        string.Concat(Enumerable.Range(0, 200).Select(i => $".compress-test-{i}{{padding:{i}px;color:#123456}}")));
    Put("Moona/Modules/Base/script.js", "class Example { static get value(){ return 1; } }");
    Put("Moona/Modules/Base/style.css", """
        /* url('do-not-rewrite.png') */
        :root{--ordinary-color:gold;--absolute-image:url(/assets/bg.png)}
        .base{background-image:url('./content/a.png?x=1#icon')}
        .absolute{background:url(https://cdn.example.org/a.png);mask:url(#svg);cursor:url(/shared/cursor.cur), auto}
        .data{background:url("data:image/png;base64,AAAA")}
        @font-face{font-family:Example;src:url(../fonts/example.woff2)}
        .image{background-image:image-set("content/one.png" 1x, url(content/two.png) 2x type("image/png"))}
        .literal::before{content:"url(fake.png)"}
        """);
    Put("Moona/Modules/CssOnly/style.css", ".cssOnly{color:gold}");
    Put("Moona/Pages/EmptyModules/scheme.json", "{}");
    Put("Moona/Pages/EmptyModules/script.js", "export function EmptyModulesUIS(){}");
    Put("Moona/my-app.js", "// unrelated");
    Put("Moona/custom-manifest.json", "{}");
    Put("Moona/extra-serviceworker.js", "// unrelated");
    Put("Moona/Pages/Home/vendor.min.js", "// unrelated");

    var settings = new ClientSettings
    {
        WwwrootPath = dir, WwwrootScope = "/Moona/", MinifyAssets = false,
        BaseUrl = "https://moona.example/", Name = "MOONA", NameShort = "MOONA", Description = "Shop",
        TwitterSite = "@moona", GoogleTagmanagerCode = "GTM-ABC"
    };

    var seo = new SeoPageOptions
    {
        Title = "Куртка < & \"A\"", Description = "A & B", Path = "/uz/ru/shop?a=1&b=2",
        Lang = "ru", Icon192 = new ImageDto { Url = "/icon.png", EncodingFormat = "image/png" },
        Alternates = [new AlternateDto { Language = "en", Url = "https://moona.example/en/?a=1&b=2" }],
        SchemaOrgsJson = """{"x":"</ScRiPt><script>bad</script>"}"""
    };
    const string model = """{"text":"</script><script>bad</script>","x":"кириллица"}""";

    var debug = new Root(settings, true);
    Assert(!Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Any(p =>
            p.EndsWith(".zst") || p.EndsWith(".br") || p.EndsWith(".gz")),
        "debug never precompresses source files");
    var html = Render(debug, key, seo, model);
    Assert(html.Contains("<html lang=\"ru\">"), "language attribute");
    Assert(html.Contains("Куртка &lt; &amp; &quot;A&quot;"), "HTML title escaping");
    Assert(html.Contains("https://moona.example/uz/ru/shop?a=1&amp;b=2"), "canonical resolved and escaped");
    Assert(html.Contains("twitter:site\" content=\"@moona"), "proper configured Twitter name");
    Assert(html.Contains("sizes=\"192x192\""), "192px icon");
    Assert(html.Contains("hreflang=\"en\""), "hreflang");
    Assert(html.Contains("modulepreload"), "modulepreload");
    Assert(!html.Contains("<script>bad</script>"), "raw script injection prevented");
    Assert(GetJson(html, "page-model").GetProperty("text").GetString() == "</script><script>bad</script>", "JSON round-trip");
    Assert(seo.UrlCanonical is null, "SEO was not mutated");
    var utf8Html = RenderUtf8(debug, key, seo, Encoding.UTF8.GetBytes(model));
    Assert(utf8Html == html, "UTF-8 and string HTML have identical output");
    // Place a supplementary Unicode character at the encoding chunk boundary.
    var largeText = new string('x', 4086) + "😀" + new string('я', 4100) + "</ScRiPt>";
    var largeModel = "{\"text\":\"" + largeText + "\"}";
    var largeString = Render(debug, key, seo, largeModel);
    var largeUtf8 = RenderUtf8(debug, key, seo, Encoding.UTF8.GetBytes(largeModel));
    Assert(largeString == largeUtf8 && GetJson(largeUtf8, "page-model").GetProperty("text").GetString() == largeText,
           "large UTF-8 model roundtrip including surrogate boundaries and script end");
    Assert(Regex.Matches(html, "<script src=\"/Moona/Modules/Base/script.js\"").Count == 1, "module deduplication");
    Assert(html.Contains("/Moona/Modules/CssOnly/style.css"), "direct CSS file");
    Assert(Render(debug, "/Moona/Pages/EmptyModules", seo, null).Contains("EmptyModulesUIS"), "missing modules");
    Assert(!Render(debug, "/missing", seo, null, false).Contains("html"), "unknown page");

    // Same-size inputs must remain distinct, including under concurrent access.
    Parallel.For(0, 100, i =>
    {
        var title = $"Product {i:D3}";
        var body = Render(debug, key, new SeoPageOptions { Title = title, Path = "/p" }, $"{{\"id\":{i}}}");
        Assert(body.Contains("<title>" + title + "</title>"), "concurrent SEO " + title);
        Assert(GetJson(body, "page-model").GetProperty("id").GetInt32() == i, "concurrent model");
    });

    var prod = new Root(settings, false);
    var production = Render(prod, key, seo, model);
    string ScriptUrl(string page) => Regex.Match(page, "href=\"([^\"]+\\.(?:min|raw)\\.js)\"").Groups[1].Value;
    string[] CssUrls(string page) => Regex.Matches(page, "rel=\"stylesheet\" href=\"([^\"]+)\"")
        .Select(m => m.Groups[1].Value).ToArray();
    var firstScript = ScriptUrl(production);
    var firstCss = CssUrls(production).Single();
    string AssetVersion(string url) => Regex.Match(url, @"\.([0-9a-f]{64})\.(?:min|raw)\.").Groups[1].Value;
    Assert(AssetVersion(firstScript).Length == 64 && AssetVersion(firstCss).Length == 64 &&
           AssetVersion(firstScript) == AssetVersion(firstCss), "shared JS/CSS generation");
    var unrelatedPage = "/Moona/Pages/EmptyModules";
    var unrelatedScript = ScriptUrl(Render(prod, unrelatedPage, seo, null));
    Assert(firstScript.Length > 0, "production bundle URL");
    Assert(Regex.IsMatch(firstScript, @"\.[0-9a-f]{64}\.(min|raw)\.js$"), "content version");
    string Local(string url) => Path.Combine(dir, url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
    Assert(File.Exists(Local(firstScript)), "bundle exists");
    Assert(File.ReadAllText(Local(firstScript)).Split("class Example").Length == 2, "no duplicate JS definitions");
    Assert(firstCss.StartsWith(key + "/style.") && File.Exists(Local(firstCss)), "one page CSS bundle");
    var bundledCss = File.ReadAllText(Local(firstCss));
    var cssPath = Local(firstCss);
    var cssBytes = File.ReadAllBytes(cssPath);
    var compressedPaths = new List<string> { cssPath + ".br", cssPath + ".gz" };
    foreach (var suffix in new[] { ".br", ".gz" })
    {
        using var input = File.OpenRead(cssPath + suffix);
        using Stream decoder = suffix == ".br"
            ? new BrotliStream(input, CompressionMode.Decompress)
            : new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        decoder.CopyTo(output);
        Assert(output.ToArray().SequenceEqual(cssBytes), "production Root compressed CSS roundtrip " + suffix);
    }
    if (File.Exists(cssPath + ".zst"))
    {
        compressedPaths.Add(cssPath + ".zst");
        Assert(File.ReadAllBytes(cssPath + ".zst").Take(4).SequenceEqual(new byte[] { 0x28, 0xB5, 0x2F, 0xFD }),
            "production Root Zstandard frame");
    }
    var sidecarTime = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    foreach (var sidecar in compressedPaths) File.SetLastWriteTimeUtc(sidecar, sidecarTime);

    Assert(bundledCss.Contains("/Moona/Modules/Base/content/a.png?x=1#icon"), "relative CSS resource rebased");
    Assert(bundledCss.Contains("/Moona/Modules/Base/../fonts/example.woff2"), "parent directory URL");
    Assert(bundledCss.Contains("/Moona/Modules/Base/content/one.png") &&
           bundledCss.Contains("/Moona/Modules/Base/content/two.png") &&
           bundledCss.Contains("type(\"image/png\")"), "image-set URLs and MIME string");
    Assert(bundledCss.Contains("https://cdn.example.org/a.png") && bundledCss.Contains("url(#svg)") &&
           bundledCss.Contains("url(/shared/cursor.cur)") && bundledCss.Contains("data:image/png;base64,AAAA"),
           "absolute, fragment and data URLs unchanged");
    Assert(bundledCss.Contains("/* url('do-not-rewrite.png') */") &&
           bundledCss.Contains("content:\"url(fake.png)\""), "comments and non-URL strings unchanged");
    Assert(bundledCss.IndexOf(".base", StringComparison.Ordinal) < bundledCss.IndexOf(".cssOnly", StringComparison.Ordinal) &&
           bundledCss.IndexOf(".cssOnly", StringComparison.Ordinal) < bundledCss.IndexOf(".page", StringComparison.Ordinal),
           "module and page CSS cascade order");
    Assert(production.Contains("/Moona/manifest.json") && File.Exists(Local("/Moona/manifest.json")), "scoped manifest");
    var appUrl = Regex.Match(production, "src=\"(/Moona/app\\.[0-9a-f]{64}\\.raw\\.js)\"").Groups[1].Value;
    Assert(appUrl.Length > 0 && File.Exists(Local(appUrl)) && File.Exists(Local("/Moona/app.js")),
           "versioned bootstrap and legacy URL");
    Assert(production.IndexOf("charset=\"utf-8\"", StringComparison.Ordinal) <
           production.IndexOf("rel=\"modulepreload", StringComparison.Ordinal) &&
           production.IndexOf("rel=\"modulepreload", StringComparison.Ordinal) <
           production.IndexOf("Google Tag Manager", StringComparison.Ordinal) &&
           production.IndexOf("rel=\"preload\" as=\"style", StringComparison.Ordinal) <
           production.IndexOf("<title>", StringComparison.Ordinal) &&
           production.IndexOf(appUrl, StringComparison.Ordinal) <
           production.IndexOf("type=\"module", StringComparison.Ordinal),
           "early asset discovery without changing bootstrap execution order");
    Assert(File.ReadAllText(Local("/Moona/app.js")).Contains("/Moona/serviceworker.js") && File.Exists(Local("/Moona/serviceworker.js")), "scoped worker");
    Assert(production.Contains("<body><!-- Google Tag Manager (noscript) -->"), "noscript in body");

    File.SetLastWriteTimeUtc(Local(firstScript), new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    var oldTime = File.GetLastWriteTimeUtc(Local(firstScript));
    File.SetLastWriteTimeUtc(Local(firstCss), oldTime);
    var oldCssTime = File.GetLastWriteTimeUtc(Local(firstCss));
    var unchanged = Render(new Root(settings, false), key, seo, model);
    var nextScript = ScriptUrl(unchanged);
    Assert(firstScript == nextScript && File.GetLastWriteTimeUtc(Local(nextScript)) == oldTime, "unchanged JS reused, not rewritten");
    Assert(CssUrls(unchanged).Single() == firstCss && File.GetLastWriteTimeUtc(Local(firstCss)) == oldCssTime,
           "unchanged CSS reused, not rewritten");
    Assert(compressedPaths.All(p => File.GetLastWriteTimeUtc(p) == sidecarTime), "warm Root does not recompress unchanged files");
    Assert(!File.Exists(Local(firstScript) + ".gz") && !File.Exists(Local(firstScript) + ".br") &&
        !File.Exists(Local(firstScript) + ".zst"), "tiny JS is not precompressed");
    // A missing variant is repaired independently without recompressing the
    // remaining encodings or regenerating the bundle.
    File.Delete(cssPath + ".gz");
    _ = new Root(settings, false);
    using (var input = File.OpenRead(cssPath + ".gz"))
    using (var gzip = new GZipStream(input, CompressionMode.Decompress))
    using (var output = new MemoryStream())
    {
        gzip.CopyTo(output);
        Assert(output.ToArray().SequenceEqual(cssBytes), "missing gzip repaired on Root startup");
    }
    Assert(compressedPaths.Where(p => !p.EndsWith(".gz")).All(p => File.GetLastWriteTimeUtc(p) == sidecarTime)
        && File.GetLastWriteTimeUtc(cssPath) == oldCssTime, "repair affects only missing sidecar");

    Put("Moona/Modules/Base/script.js", "class Example { static get value(){ return 2; } }");
    var changedRoot = new Root(settings, false);
    var changed = Render(changedRoot, key, seo, model);
    var changedScript = ScriptUrl(changed);
    var changedCss = CssUrls(changed).Single();
    Assert(changedScript != firstScript && File.Exists(Local(firstScript)), "JS version changes, older asset preserved");
    Assert(changedCss != firstCss && AssetVersion(changedCss) == AssetVersion(changedScript) && File.Exists(Local(firstCss)) &&
           File.GetLastWriteTimeUtc(Local(firstCss)) == oldCssTime &&
           File.ReadAllText(Local(changedCss)) == bundledCss,
           "JS-only change publishes a fresh coordinated CSS generation; older CSS is intact");
    Assert(File.Exists(Local(changedCss) + ".gz") && compressedPaths.All(File.Exists),
           "new generation gets fresh sidecars; existing clients retain old sidecars");
    Assert(ScriptUrl(Render(changedRoot, unrelatedPage, seo, null)) == unrelatedScript, "unrelated page is unchanged");
    Put("Moona/Pages/Home/style.css", ".page{ color: blue; }");
    var cssChanged = Render(new Root(settings, false), key, seo, model);
    Assert(ScriptUrl(cssChanged) != changedScript && CssUrls(cssChanged).Single() != changedCss &&
           AssetVersion(ScriptUrl(cssChanged)) == AssetVersion(CssUrls(cssChanged).Single()),
           "CSS-only change publishes a fresh coordinated JS/CSS generation");
    // Now turn on the default built-in minifier and verify it is actually used.
    // Use a new source so an earlier raw fallback cannot hide a cache miss.
    Put("Moona/Modules/Base/script.js", "class Example { static get value(){ return 4; } }");
    settings.MinifyAssets = true;
    var builtInScript = ScriptUrl(Render(new Root(settings, false), key, seo, model));
    Assert(builtInScript.EndsWith(".min.js") && File.Exists(Local(builtInScript)), "built-in production minifier");
    settings.MinifyAssets = false;

    // The custom minifier must agree with the prebuild workflow on its cache key.
    settings.AssetMinifierCacheKey = FixtureMinifier.Key;
    settings.RequirePrebuiltAssets = true;
    Expect<FileNotFoundException>(() => new Root(settings, false), "missing prebuilt asset");
    var minifier = new FixtureMinifier();
    var prepared = AssetCompiler.Prepare(dir, settings.WwwrootScope, minifier);
    Assert(prepared.Minified > 0 && prepared.Pages == 2 && minifier.Calls > 0, "build-time compiler");
    var prebuilt = Render(new Root(settings, false), key, seo, model);
    var prebuiltScript = ScriptUrl(prebuilt);
    var prebuiltCss = CssUrls(prebuilt).Single();
    Assert(prebuiltCss.EndsWith(".min.css") && File.Exists(Local(prebuiltCss)), "strict runtime uses one prebuilt CSS");
    Assert(prebuiltScript.EndsWith(".min.js") && File.Exists(Local(prebuiltScript)), "strict runtime uses prebuilt asset");
    int callsBefore = minifier.Calls;
    var repeated = AssetCompiler.Prepare(dir, settings.WwwrootScope, minifier);
    Assert(repeated.Reused > 0 && repeated.Minified == 0 && minifier.Calls == callsBefore, "no repeated minification");

    Put("Moona/Modules/Base/script.js", "class Example { static get value(){ return 3; } }");
    Expect<FileNotFoundException>(() => new Root(settings, false), "changed sources invalidate prebuilt cache");
    AssetCompiler.Prepare(dir, settings.WwwrootScope, minifier);
    var updatedPrebuilt = Render(new Root(settings, false), key, seo, model);
    Assert(ScriptUrl(updatedPrebuilt) != prebuiltScript && CssUrls(updatedPrebuilt).Single() != prebuiltCss,
           "prebuilt page pairs update together");
    settings.AssetMinifier = minifier;
    Expect<ArgumentException>(() => new Root(settings, false), "strict mode rejects runtime minifier");
    settings.AssetMinifier = null;
    settings.RequirePrebuiltAssets = false;
    var failed = AssetCompiler.Prepare(dir, settings.WwwrootScope, new FailingMinifier());
    Assert(failed.Raw > 0, "failed minifier publishes raw only");
    Expect<InvalidOperationException>(() => AssetCompiler.Prepare(dir, settings.WwwrootScope, new FailingMinifier(), true), "strict tool rejects minification errors");
    settings.AssetMinifierCacheKey = new FailingMinifier().CacheKey;
    var rawPath = ScriptUrl(Render(new Root(settings, false), key, seo, model));
    Assert(rawPath.EndsWith(".raw.js"), "raw fallback matches prebuild");
    foreach (var name in new[] {"Moona/my-app.js", "Moona/custom-manifest.json", "Moona/extra-serviceworker.js", "Moona/Pages/Home/vendor.min.js"})
        Assert(File.Exists(Local(name)), "unrelated file kept");
    // Incompatible CSS is isolated, but consecutive ordinary sheets still merge.
    Put("Moona/Modules/Base/style.css", "@import \"./theme.css\"; :root{--ordinary-color:gold} .base{background:url('./content/a.png')}");
    var imports = CssUrls(Render(new Root(settings, false), key, seo, model));
    Assert(imports.Length == 2 && imports[0].StartsWith("/Moona/Modules/Base/style.") &&
           imports[1].StartsWith(key + "/style."), "ordered fallback only for @import stylesheet");
    Assert(File.ReadAllText(Local(imports[0])).Contains("@import \"./theme.css\"") &&
           File.ReadAllText(Local(imports[1])).Contains(".cssOnly") &&
           File.ReadAllText(Local(imports[1])).Contains(".page"), "fallback preserves URL and cascade");
    Put("Moona/Modules/Base/style.css", "@namespace svg url(http://www.w3.org/2000/svg); :root{--color:gold} .base{color:var(--color)}");
    var namespaces = CssUrls(Render(new Root(settings, false), key, seo, model));
    Assert(namespaces.Length == 2, "ordinary color variables do not force all styles to split");
    Put("Moona/Modules/Base/style.css", "@import \"./theme.css\"; :root{--ordinary-color:gold} .base{background:url('./content/a.png')}");
    // An imported stylesheet can publish custom properties whose URLs are
    // resolved by declarations in other sheets. Preserve original directories.
    Put("Moona/Pages/Home/style.css", ".page{background:var(--imported-picture)}");
    var importedVariables = CssUrls(Render(new Root(settings, false), key, seo, model));
    Assert(importedVariables.Length == 3, "import + variable consumers preserve directories");
    // Relative URLs stored in CSS variables resolve at the use site.
    Put("Moona/Modules/Base/style.css", ":root{--picture:url(relative.png)}");
    Put("Moona/Pages/Home/style.css", ".page{background:var(--picture)}");
    var variableCss = CssUrls(Render(new Root(settings, false), key, seo, model));
    Assert(variableCss.Length == 3 && variableCss[0].StartsWith("/Moona/Modules/Base/style.") &&
           variableCss[1].StartsWith("/Moona/Modules/CssOnly/style.") && variableCss[2].StartsWith(key + "/style."),
           "relative custom-property URL preserves every original stylesheet directory");
    // Build API reports current files and page generation, not obsolete bundles.
    var buildA = AssetCompiler.PrepareWithFiles(dir, settings.WwwrootScope);
    var pageA = buildA.Pages.Single(p => p.Page == key);
    Assert(pageA.Generation.Length == 64 && buildA.Files.All(File.Exists) &&
           buildA.Files.Contains(Local(pageA.Script!)) && pageA.Styles.All(u => buildA.Files.Contains(Local(u))),
           "current asset file list and page generation");
    Put("Moona/Pages/Home/script.js", "export function HomeUIS(){ window.result = 123; }");
    var buildB = AssetCompiler.PrepareWithFiles(dir, settings.WwwrootScope);
    var pageB = buildB.Pages.Single(p => p.Page == key);
    Assert(pageA.Generation != pageB.Generation && pageA.Script != pageB.Script &&
           !pageA.Styles.Intersect(pageB.Styles).Any() && !buildB.Files.Contains(Local(pageA.Script!)),
           "page generation updates both asset sets and excludes obsolete files");

    // Known built-in parser failures are not retried on every startup; strict
    // builds still reattempt and fail rather than accepting the cached fallback.
    Put("Moona/Pages/Broken/scheme.json", "{}");
    Put("Moona/Pages/Broken/script.js", "function {");
    var rawA = AssetCompiler.PrepareWithFiles(dir, settings.WwwrootScope);
    var broken = rawA.Pages.Single(p => p.Page == "/Moona/Pages/Broken");
    Assert(broken.Script!.EndsWith(".raw.js") && File.Exists(Local(broken.Script) + ".alga-failed"),
           "built-in failure marker");
    var rawB = AssetCompiler.PrepareWithFiles(dir, settings.WwwrootScope);
    Assert(rawB.Pages.Single(p => p.Page == broken.Page).Script == broken.Script &&
           rawB.Report.Raw == 0 && rawB.Report.Minified == 0, "built-in fallback cache reuse");
    Expect<InvalidOperationException>(() => AssetCompiler.Prepare(dir, settings.WwwrootScope, true),
           "strict build does not accept cached raw failures");
    // Root-level page, no nested directories necessary.
    Put("scheme.json", "{}");
    Put("script.js", $"export function {Path.GetFileName(dir).Replace('-', '_')}UIS(){{}}");
    var unscoped = new Root(new ClientSettings { WwwrootPath = dir, BaseUrl = settings.BaseUrl, NameShort = settings.NameShort }, true);
    Assert(Render(unscoped, "/", seo, null).Contains("modulepreload\" href=\"/script.js"), "root page key");

    var reusable = new JsonBuilder().AddNested("child", b => b.AddString("hello", "world"));
    Assert(Encoding.UTF8.GetString(reusable.ToUtf8Json()) == reusable.ToJson(false), "UTF-8 JSON builder parity");
    var a = reusable.BuildJsonObject();
    var b = reusable.BuildJsonObject();
    a["child"]!["hello"] = "changed";
    Assert(b["child"]!["hello"]!.GetValue<string>() == "world" && reusable.ToJson(false).Contains("world"), "independent JSON objects");

    // Explicit DTO metadata works with default reflection disabled, including
    // DTO arrays, scalar/collection values and Schema.org's nested builders.
    var dto = new TestDto("MOONA", 125.50m);
    var complex = new JsonBuilder()
        .Add("dto", dto, TestJsonContext.Default.TestDto)
        .AddArrayFrom("dtos", new[] { dto }, TestJsonContext.Default.TestDto)
        .Add("ints", new[] { 1, 2, 3 })
        .Add("decimal", 125.50m)
        .Add("map", new Dictionary<string, string> { ["language"] = "uz" })
        .Add("bytes", new byte[] { 1, 2, 3 })
        .Add("enum", TestEnum.Big)
        .AddArray("mixed", null, "hello", true, new[] { 1, 2 })
        .AddDictionary(new Dictionary<string, object?> { ["explicitNull"] = null });
    var buffer = new ArrayBufferWriter<byte>();
    using (var writer = new Utf8JsonWriter(buffer))
    {
        complex.WriteTo(writer);
        writer.Flush();
    }
    using var parsedJson = JsonDocument.Parse(buffer.WrittenMemory);
    var obj = parsedJson.RootElement;
    Assert(obj.GetProperty("dto").GetProperty("Name").GetString() == "MOONA", "custom AOT DTO");
    Assert(obj.GetProperty("dtos")[0].GetProperty("Price").GetDecimal() == 125.50m, "AOT DTO array");
    Assert(obj.GetProperty("ints").GetArrayLength() == 3 && obj.GetProperty("map").GetProperty("language").GetString() == "uz", "typed collection/dictionary");
    Assert(obj.GetProperty("bytes").GetString() == "AQID" && obj.GetProperty("enum").GetUInt64() == ulong.MaxValue, "bytes and unsigned enum");
    Assert(obj.GetProperty("explicitNull").ValueKind == JsonValueKind.Null, "explicit null");
    Assert(complex.BuildJsonObject()["map"]!["language"]!.GetValue<string>() == "uz", "JSON DOM");
    Expect<NotSupportedException>(() => new JsonBuilder().Add("unregistered", new TestDto("X", 1)).ToJson(false), "arbitrary DTO requires metadata");
    using var schema = JsonDocument.Parse(new SchemaOrgJsonBuilder().WithContext()
        .WithTypeOrganization("https://moona.example/", "MOONA", sameAs: ["https://moona.example/social"])
        .ToJson(false));
    Assert(schema.RootElement.GetProperty("sameAs").GetArrayLength() == 1, "SchemaOrg AOT");
    var telegram = TelegramInitDataValidator.Parse("auth_date=123&user=" + Uri.EscapeDataString("""{"id":123,"first_name":"Test","language_code":"ru"}"""));
    Assert(telegram.user?.id == 123 && telegram.user.first_name == "Test", "Telegram source generated JSON");

    var rss = new Alga.wwwcore.Helpers.RssFeed.Builder("Title", "https://moona.example/", "Description");
    using var rssStream = await rss.GenerateXmlStreamAsync(new() { ReqItems = [new() { Title = "X", Link = "https://moona.example/", ImageUrl = "https://img.example/x?a=1&b=2", ImageLengthBytes = 100 }] });
    Assert(rssStream.CanRead && rssStream.Position == 0, "RSS returned open and rewound");
    Assert(XDocument.Load(rssStream).Descendants("enclosure").Single().Attribute("length")?.Value == "100", "RSS enclosure length");
    var yandex = new Alga.wwwcore.Helpers.YandexEventsFeed.Builder("Title", "https://moona.example/", "Description");
    var yandexBytes = yandex.GenerateXmlInBytes(new() { Items = [new() { Title = "Event", Link = "https://moona.example/a?x=1&y=2", EventDateUtc = DateTime.UtcNow, ImageUrl = "https://img.example/a?x=1&y=\"2\"" }] });
    var yandexXml = XDocument.Parse(Encoding.UTF8.GetString(yandexBytes));
    Assert(yandexXml.Descendants(XName.Get("content", "http://search.yahoo.com/mrss/")).Single().Attribute("url")?.Value.Contains("&y=\"2\"") == true, "Yandex XML attributes escaped");

    var market = new Alga.wwwcore.Helpers.YandexMarketLanguage.Builder("MOONA", "MOONA", "https://moona.example/", "USD");
    using var marketStream = market.GenerateXmlStream(new()
    {
        Offers =
        [
            new() { Id = "1", Url = "https://moona.example/a", Name = "A", Price = 1m, CategoryId = null },
            new() { Id = "2", Url = "https://moona.example/b", Name = "B", Price = 2m, CategoryId = "42" }
        ]
    });
    var marketOffers = XDocument.Load(marketStream).Descendants("offer").ToArray();
    Assert(marketOffers.Length == 2 && marketOffers[0].Element("categoryId") is null &&
           marketOffers[1].Element("categoryId")?.Value == "42", "Yandex Market nullable category ID");

    var sitemap = Alga.wwwcore.Helpers.SitemapXML.Builder.GenerateString(new() { Urls = [new() { Loc = "https://moona.example/a?x=1&y=2", AlternateUrls = new() { ["ru"] = "https://moona.example/ru" } }] });
    var xml = XDocument.Parse(sitemap);
    Assert(xml.Descendants(XName.Get("loc", "http://www.sitemaps.org/schemas/sitemap/0.9")).Single().Value.EndsWith("&y=2"), "streamed sitemap");

    const string token = "test-token";
    var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    string Signed(long ts)
    {
        var check = $"auth_date={ts}\nquery_id=q";
        var secret = HMACSHA256.HashData("WebAppData"u8, Encoding.UTF8.GetBytes(token));
        var hash = Convert.ToHexStringLower(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(check)));
        return $"query_id=q&auth_date={ts}&hash={hash}";
    }
    Assert(TelegramInitDataValidator.IsValid(Signed(timestamp), token, TimeSpan.FromMinutes(5)), "Telegram HMAC");
    Assert(!TelegramInitDataValidator.IsValid(Signed(timestamp - 3600), token, TimeSpan.FromMinutes(5)), "Telegram stale data rejected");
    Assert(!TelegramInitDataValidator.IsValid(Signed(timestamp) + "&query_id=q", token), "duplicate keys rejected");
    Assert(!TelegramInitDataValidator.IsValid(Signed(timestamp).Replace("query_id=q", "query_id=bad"), token), "tampered data rejected");
    Console.WriteLine("All regression tests passed.");
}
finally { Directory.Delete(dir, recursive: true); }

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void Expect<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException("FAILED: " + message);
}

static string Render(Root root, string key, SeoPageOptions seo, string? model, bool expected = true)
{
    using var stream = new MemoryStream();
    var writer = PipeWriter.Create(stream, new StreamPipeWriterOptions(leaveOpen: true));
    Assert(root.TryWriteHtml(writer, key, seo, model) == expected, "TryWriteHtml outcome");
    writer.FlushAsync().AsTask().GetAwaiter().GetResult();
    writer.Complete();
    return Encoding.UTF8.GetString(stream.ToArray());
}

static string RenderUtf8(Root root, string key, SeoPageOptions seo, ReadOnlySpan<byte> model)
{
    using var stream = new MemoryStream();
    var writer = PipeWriter.Create(stream, new StreamPipeWriterOptions(leaveOpen: true));
    Assert(root.TryWriteHtmlUtf8(writer, key, seo, model), "TryWriteHtmlUtf8 outcome");
    writer.FlushAsync().AsTask().GetAwaiter().GetResult();
    writer.Complete();
    return Encoding.UTF8.GetString(stream.ToArray());
}

static JsonElement GetJson(string html, string id)
{
    var text = Regex.Match(html, "<script id=\"" + id + "\" type=\"application/json\">(.*?)</script>", RegexOptions.Singleline).Groups[1].Value;
    using var document = JsonDocument.Parse(text);
    return document.RootElement.Clone();
}


internal sealed record TestDto(string Name, decimal Price);
[JsonSerializable(typeof(TestDto))]
internal partial class TestJsonContext : JsonSerializerContext { }
internal enum TestEnum : ulong { Big = ulong.MaxValue }

internal sealed class FixtureMinifier : IAssetMinifier
{
    internal const string Key = "test-fixture-v1";
    public string CacheKey => Key;
    public int Calls { get; private set; }
    public AssetMinificationResult Minify(string source, string extension)
    {
        Calls++;
        return new AssetMinificationResult(source);
    }
}
internal sealed class FailingMinifier : IAssetMinifier
{
    public string CacheKey => "test-failing-v1";
    public AssetMinificationResult Minify(string source, string extension)
        => new(null, "intentional failure");
}
