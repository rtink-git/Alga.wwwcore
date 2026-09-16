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
        var wwwrootPath = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot");

        if (!Directory.Exists(wwwrootPath))
            throw new DirectoryNotFoundException(
                $"Required wwwroot directory not found at: {wwwrootPath}");

        var scope = clientSettings.WwwrootScope;

        var reqBaseMetaGenerator = new HtmlGenerator.BaseMetaGenerator.Req
        {
            IsDebug = IsDebug,
            Version = version,
            BingSiteVerification = _clientOptions.BingSiteVerification,
            GoogleAnalyticsCode = _clientOptions.GoogleAnalyticsCode,
            GoogleFontsUrl = _clientOptions.GoogleFontsUrl,
            GoogleSiteVerification = _clientOptions.GoogleSiteVerification,
            PreconnectUrls = _clientOptions.PreconnectUrls,
            ThemeColor = _clientOptions.ThemeColor,
            UseMessagePack = _clientOptions.UseMessagePack,
            UseTelegram = _clientOptions.UseTelegram,
            YandexMetrikaCode = _clientOptions.YandexMetrikaCode,
            YandexVerificationCode = _clientOptions.YandexVerificationCode,
            ScopeSegment = scope
        };

        BaseMetaHeadHtml =
            new HtmlGenerator.BaseMetaGenerator.Builder()
                .Do(reqBaseMetaGenerator);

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

        if (!IsDebug)
        {
            var reqManifestJson = new FileGenerators.ManifestJson.Req
            {
                Version = version,
                DirectoryPath = wwwrootPath,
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
                DirectoryPath = wwwrootPath,
                Version = version,
                BackgroundColor = _clientOptions.BackgroundColor
            };

            new FileGenerators.AppJs.Builder()
                .Do(reqAppJs);

            var reqServiceworkerJs = new FileGenerators.ServiceworkerJs.Req
            {
                Schemes = Pages,
                DirectoryPath = wwwrootPath,
                Version = version,
                OfflinePageUrl = _clientOptions.OfflinePageUrlPath,
                CacheUrls = _clientOptions.CacheUrls
            };

            new FileGenerators.ServiceworkerJs.Builder()
                .Do(reqServiceworkerJs);

            foreach (var page in Pages)
            {
                var reqPageJsFile = new HtmlGenerator.PageJsFile.Req
                {
                    Version = version,
                    Key = page.Key,
                    DirectoryPath = wwwrootPath,
                    PageModel = page.Value,
                    PageModules = PagesModules,
                    ScopeSegment = scope
                };

                new HtmlGenerator.PageJsFile.Builder()
                    .Create(reqPageJsFile);

                var reqPageCssFile = new HtmlGenerator.PageCssFile.Req
                {
                    Version = version,
                    Key = page.Key,
                    DirectoryPath = wwwrootPath,
                    PageModel = page.Value,
                    PageModules = PagesModules,
                    ScopeSegment = scope
                };

                new HtmlGenerator.PageCssFile.Builder()
                    .Create(reqPageCssFile);
            }
        }
    }
}