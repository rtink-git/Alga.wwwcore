using System.Text;
using System.Net;

namespace Alga.wwwcore.Core.HtmlGenerator.BaseMetaGenerator;

public class Builder
{
    internal const string DocumentHead = """
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1.0">
        """;

    public StringBuilder Do(Req req)
    {
        var sb = new StringBuilder();
        sb.Append(DocumentHead);

        // ---------- Analytics ----------

        if (!req.IsDebug)
        {
            // Google Tag Manager has priority over direct Google Analytics
            if (!string.IsNullOrWhiteSpace(req.GoogleTagmanagerCode))
            {
                sb.Append(GoogleTagManagerScript(req.GoogleTagmanagerCode));
            }
            else if (!string.IsNullOrWhiteSpace(req.GoogleAnalyticsCode))
            {
                sb.Append(GoogleAnalyticsScript(req.GoogleAnalyticsCode));
            }

            if (!string.IsNullOrWhiteSpace(req.YandexMetrikaCode))
            {
                sb.Append(YandexMetrikaScripts(req.YandexMetrikaCode));
            }
        }

        // ---------- Site Verification ----------

        if (!string.IsNullOrEmpty(req.YandexVerificationCode))
            sb.Append($$"""
                <meta name="yandex-verification" content="{{WebUtility.HtmlEncode(req.YandexVerificationCode)}}">
                """);

        if (!string.IsNullOrEmpty(req.GoogleSiteVerification))
            sb.Append($$"""
                <meta name="google-site-verification" content="{{WebUtility.HtmlEncode(req.GoogleSiteVerification)}}">
                """);

        if (!string.IsNullOrEmpty(req.BingSiteVerification))
            sb.Append($$"""
                <meta name="msvalidate.01" content="{{WebUtility.HtmlEncode(req.BingSiteVerification)}}">
                """);

        // ---------- Preconnect ----------

        var preconnects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (req.PreconnectUrls?.Length > 0)
        {
            foreach (var url in req.PreconnectUrls)
                if (!string.IsNullOrWhiteSpace(url) && preconnects.Add(url.TrimEnd('/')))
                    sb.Append(PreconnectLink(url, true));
        }

        // ---------- Google Fonts ----------

        if (req.GoogleFontsUrl is { Length: > 0 })
        {
            if (preconnects.Add("https://fonts.googleapis.com")) sb.Append(PreconnectLink("https://fonts.googleapis.com"));
            if (preconnects.Add("https://fonts.gstatic.com")) sb.Append(PreconnectLink("https://fonts.gstatic.com", true));

            var fontsUrl = req.GoogleFontsUrl.Contains("display=", StringComparison.OrdinalIgnoreCase)
                ? req.GoogleFontsUrl
                : req.GoogleFontsUrl + (req.GoogleFontsUrl.Contains('?') ? "&" : "?") + "display=swap";
            fontsUrl = WebUtility.HtmlEncode(fontsUrl);

            sb.Append($"""
                <link rel="preload" as="style" href="{fontsUrl}" onload="this.onload=null;this.rel='stylesheet'">
                <noscript><link rel="stylesheet" href="{fontsUrl}"></noscript>
                """);
        }

        // ---------- External Scripts ----------

        if (req.UseMessagePack)
        {
            sb.Append("""
                <script src="https://cdn.jsdelivr.net/npm/@msgpack/msgpack@2.8.0/dist.es5+umd/msgpack.min.js" defer></script>
                """);
        }

        if (req.UseTelegram)
        {
            sb.Append("""
                <script src="https://telegram.org/js/telegram-web-app.js" crossorigin="anonymous" defer></script>
                """);
        }

        // ---------- Theme ----------

        if (!string.IsNullOrEmpty(req.ThemeColor))
        {
            sb.Append($$"""
                <meta name="theme-color" content="{{WebUtility.HtmlEncode(req.ThemeColor)}}">
                """);
        }

        // ---------- PWA ----------

        if (!req.IsDebug)
        {
            var scopePrefix = string.IsNullOrEmpty(req.ScopeSegment)
                ? ""
                : WebUtility.HtmlEncode($"/{req.ScopeSegment}");

            sb.Append($"<link rel=\"manifest\" href=\"{scopePrefix}/manifest.json\">");
            var appUrl = req.AppScriptUrl is { Length: > 0 } url
                ? WebUtility.HtmlEncode(url) : scopePrefix + "/app.js";
            sb.Append($"<script src=\"{appUrl}\" defer></script>");
        }

        return sb;
    }

    // ---------- Body Start ----------

    public StringBuilder DoBodyStart(Req req)
    {
        var sb = new StringBuilder();

        if (req.IsDebug)
            return sb;

        if (!string.IsNullOrWhiteSpace(req.GoogleTagmanagerCode))
        {
            sb.Append(
                GoogleTagManagerNoScript(req.GoogleTagmanagerCode)
            );
        }

        if (!string.IsNullOrWhiteSpace(req.YandexMetrikaCode))
        {
            sb.Append(
                YandexMetrikaNoScript(req.YandexMetrikaCode)
            );
        }

        return sb;
    }

    // ---------- Preconnect ----------

    static string PreconnectLink(
        string url,
        bool isCrossorigin = false)
    {
        return "<link rel=\"preconnect\" href=\"" +
               WebUtility.HtmlEncode(url) +
               "\"" +
               (isCrossorigin ? " crossorigin" : "") +
               ">";
    }

    // ---------- Google Analytics ----------

    static string GoogleAnalyticsScript(string googleAnalyticsCode) =>
        string.IsNullOrWhiteSpace(googleAnalyticsCode)
            ? string.Empty
            : $$"""
                <script async src="https://www.googletagmanager.com/gtag/js?id={{Uri.EscapeDataString(googleAnalyticsCode)}}"></script>
                <script>
                    window.dataLayer = window.dataLayer || [];

                    function gtag() {
                        dataLayer.push(arguments);
                    }

                    gtag('js', new Date());
                    gtag('config', {{JsLiteral.String(googleAnalyticsCode)}});
                </script>
                """;

    // ---------- Google Tag Manager ----------

    static string GoogleTagManagerScript(string googleTagManagerCode) =>
        string.IsNullOrWhiteSpace(googleTagManagerCode)
            ? string.Empty
            : $$"""
                <!-- Google Tag Manager -->
                <script>
                    (function(w,d,s,l,i){
                        w[l]=w[l]||[];
                        w[l].push({
                            'gtm.start':new Date().getTime(),
                            event:'gtm.js'
                        });

                        var f=d.getElementsByTagName(s)[0],
                            j=d.createElement(s),
                            dl=l!='dataLayer'?'&l='+l:'';

                        j.async=true;
                        j.src='https://www.googletagmanager.com/gtm.js?id='+i+dl;

                        f.parentNode.insertBefore(j,f);
                    })(window,document,'script','dataLayer',{{JsLiteral.String(googleTagManagerCode)}});
                </script>
                <!-- End Google Tag Manager -->
                """;

    static string GoogleTagManagerNoScript(string googleTagManagerCode) =>
        string.IsNullOrWhiteSpace(googleTagManagerCode)
            ? string.Empty
            : $$"""
                <!-- Google Tag Manager (noscript) -->
                <noscript>
                    <iframe
                        src="https://www.googletagmanager.com/ns.html?id={{Uri.EscapeDataString(googleTagManagerCode)}}"
                        height="0"
                        width="0"
                        style="display:none;visibility:hidden">
                    </iframe>
                </noscript>
                <!-- End Google Tag Manager (noscript) -->
                """;

    // ---------- Yandex Metrika ----------

    static string YandexMetrikaScripts(string yandexMetrikaCode) =>
        !long.TryParse(yandexMetrikaCode, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var metrikaId) || metrikaId <= 0
            ? string.Empty
            : $$"""
                <script>
                    (function(m,e,t,r,i,k,a){
                        m[i]=m[i]||function(){
                            (m[i].a=m[i].a||[]).push(arguments)
                        };

                        m[i].l=1*new Date();

                        for(var j=0;j<document.scripts.length;j++){
                            if(document.scripts[j].src===r){
                                return;
                            }
                        }

                        k=e.createElement(t),
                        a=e.getElementsByTagName(t)[0],
                        k.async=1,
                        k.src=r,
                        a.parentNode.insertBefore(k,a);

                    })(window,document,"script",
                    "https://mc.yandex.ru/metrika/tag.js?id={{metrikaId.ToString(System.Globalization.CultureInfo.InvariantCulture)}}",
                    "ym");

                    ym({{metrikaId.ToString(System.Globalization.CultureInfo.InvariantCulture)}}, "init", {
                        webvisor:true,
                        clickmap:true,
                        trackLinks:true,
                        accurateTrackBounce:true
                    });
                </script>
                """;

    static string YandexMetrikaNoScript(string yandexMetrikaCode) =>
        !long.TryParse(yandexMetrikaCode, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var metrikaId) || metrikaId <= 0
            ? string.Empty
            : $$"""
                <noscript>
                    <div>
                        <img
                            src="https://mc.yandex.ru/watch/{{metrikaId.ToString(System.Globalization.CultureInfo.InvariantCulture)}}"
                            style="position:absolute;left:-9999px;"
                            alt="">
                    </div>
                </noscript>
                """;
}