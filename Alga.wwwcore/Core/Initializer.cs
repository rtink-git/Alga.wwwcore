using System.Collections.Frozen;
using System.Text;

namespace Alga.wwwcore.Core;

public class Initializer : IInitializer
{
    public bool IsDebug { get; init; }

    public FrozenDictionary<string, SchemesGenerator.PageModel> Pages { get; private set; } =
        FrozenDictionary<string, SchemesGenerator.PageModel>.Empty;

    public FrozenDictionary<string, HashSet<string>> PagesModules { get; private set; } =
        FrozenDictionary<string, HashSet<string>>.Empty;

    public StringBuilder BaseMetaHeadHtml { get; private set; }

    public string BaseBodyStartHtml { get; private set; } = string.Empty;
    public string BaseUrl { get; init; }
    public string AppNameShort { get; init; }
    public string? AppTwitterSite { get; init; }

    readonly ClientSettings _clientOptions;

    public Initializer(ClientSettings clientSettings, bool isDebug)
    {
        _clientOptions = clientSettings;

        BaseUrl = clientSettings.BaseUrl;
        AppNameShort = clientSettings.NameShort;
        AppTwitterSite = clientSettings.TwitterSite;
        IsDebug = isDebug;
        BaseMetaHeadHtml = new StringBuilder();

        var version = DateTime.UtcNow.ToString("yyyyMMddHHmm");
        var wwwrootPath = Path.GetFullPath(clientSettings.WwwrootPath ??
            Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"));

        if (!Directory.Exists(wwwrootPath))
            throw new DirectoryNotFoundException(
                $"Required wwwroot directory not found at: {wwwrootPath}");

        var scope = SchemesGenerator.Builder.NormalizeScope(clientSettings.WwwrootScope);
        var scopedPath = SchemesGenerator.Builder.LocalPath(wwwrootPath, scope);
        var scopePrefix = scope.Length == 0 ? "" : "/" + scope;

        var reqSchemesGenerator = new SchemesGenerator.Req
        {
            IsDebug = IsDebug,
            Version = version,
            DirectoryPath = wwwrootPath,
            ScopeSegment = scope
        };

        var schemesGeneratorDone =
            new SchemesGenerator.Builder().Do(reqSchemesGenerator);

        Pages = schemesGeneratorDone.Pages.ToFrozenDictionary();
        PagesModules = schemesGeneratorDone.PagesModules.ToFrozenDictionary();

        string? appScriptUrl = null;
        if (!IsDebug)
        {
            var reqManifestJson = new FileGenerators.ManifestJson.Req
            {
                Version = version,
                DirectoryPath = scopedPath,
                AssetPrefix = scopePrefix,
                StartUrl = _clientOptions.PwaStartUrl,
                Scope = _clientOptions.PwaScope,
                Name = _clientOptions.Name,
                NameShort = _clientOptions.NameShort,
                Description = _clientOptions.Description,
                BackgroundColor = _clientOptions.BackgroundColor,
                ThemeColor = _clientOptions.ThemeColor
            };

            new FileGenerators.ManifestJson.Builder()
                .Do(reqManifestJson);

            var reqAppJs = new FileGenerators.AppJs.Req
            {
                DirectoryPath = scopedPath,
                Version = version,
                ServiceWorkerUrl = scopePrefix + "/serviceworker.js",
                ServiceWorkerScope = _clientOptions.ServiceWorkerScope,
                BackgroundColor = _clientOptions.BackgroundColor
            };

            appScriptUrl = scopePrefix + "/" + new FileGenerators.AppJs.Builder().Do(reqAppJs);

            var reqServiceworkerJs = new FileGenerators.ServiceworkerJs.Req
            {
                Schemes = Pages,
                DirectoryPath = scopedPath,
                Version = version,
                OfflinePageUrl = _clientOptions.OfflinePageUrlPath,
                CacheUrls = _clientOptions.CacheUrls
            };

            new FileGenerators.ServiceworkerJs.Builder()
                .Do(reqServiceworkerJs);

            var minifier = _clientOptions.AssetMinifier;
            if (minifier is null && _clientOptions.MinifyAssets && !_clientOptions.RequirePrebuiltAssets)
                minifier = Minification.NUglifyAssetMinifier.Instance;

            var assetReport = AssetCompiler.PreparePages(wwwrootPath, scope, version, Pages, PagesModules,
                minifier, _clientOptions.AssetMinifierCacheKey,
                _clientOptions.RequirePrebuiltAssets, failOnMinificationError: false,
                files: new HashSet<string>(StringComparer.Ordinal)
                {
                    SchemesGenerator.Builder.LocalPath(wwwrootPath, appScriptUrl!)
                });
            var compression = assetReport.Compression;
            Console.WriteLine($"[Alga.wwwcore] Pages: {assetReport.Pages}; minified: {assetReport.Minified}; reused: {assetReport.Reused}; raw: {assetReport.Raw}; bundling: {assetReport.BundleElapsed.TotalMilliseconds:F1} ms; compression: {assetReport.CompressionElapsed.TotalMilliseconds:F1} ms; sidecars: {compression.Created} created, {compression.Reused} reused, {compression.Skipped} skipped, {compression.Unavailable} unavailable, {compression.Errors} errors.");
        }

        var reqBaseMetaGenerator = new HtmlGenerator.BaseMetaGenerator.Req
        {
            IsDebug = IsDebug,
            Version = version,
            BingSiteVerification = _clientOptions.BingSiteVerification,
            GoogleAnalyticsCode = _clientOptions.GoogleAnalyticsCode,
            GoogleFontsUrl = _clientOptions.GoogleFontsUrl,
            GoogleSiteVerification = _clientOptions.GoogleSiteVerification,
            GoogleTagmanagerCode = _clientOptions.GoogleTagmanagerCode,
            PreconnectUrls = _clientOptions.PreconnectUrls,
            ThemeColor = _clientOptions.ThemeColor,
            UseMessagePack = _clientOptions.UseMessagePack,
            UseTelegram = _clientOptions.UseTelegram,
            YandexMetrikaCode = _clientOptions.YandexMetrikaCode,
            YandexVerificationCode = _clientOptions.YandexVerificationCode,
            ScopeSegment = scope,
            AppScriptUrl = appScriptUrl
        };

        var baseMeta = new HtmlGenerator.BaseMetaGenerator.Builder();
        BaseMetaHeadHtml = baseMeta.Do(reqBaseMetaGenerator);
        BaseBodyStartHtml = baseMeta.DoBodyStart(reqBaseMetaGenerator).ToString();

    }
}