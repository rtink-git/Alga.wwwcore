using System.Text;

namespace Alga.wwwcore.Core.HtmlGenerator.BaseMetaGenerator;

public class Builder
{
    public StringBuilder Do(Req req)
    {
        var sb = new StringBuilder();
//<meta name="viewport" content="width=device-width, initial-scale=1.0, maximum-scale=1.0, user-scalable=no">
        sb.Append("<meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\", maximum-scale=1.0, user-scalable=no>");

        if (!string.IsNullOrEmpty(req.YandexVerificationCode)) sb.Append($$"""<meta name="yandex-verification" content="{{req.YandexVerificationCode}}">""");

        if (req.GoogleSiteVerification != null) sb.Append($$"""<meta name="google-site-verification" content="{{req.GoogleSiteVerification}}">""");

        if (req.BingSiteVerification != null) sb.Append($$"""<meta name="msvalidate.01" content="{{req.BingSiteVerification}}">""");

        if (req.PreconnectUrls?.Length > 0)
            foreach (var url in req.PreconnectUrls)
                sb.Append(PreconnectLink(url, true));

        if (req.GoogleFontsUrl is { Length: > 0 })
        {
            sb.Append(PreconnectLink("https://fonts.googleapis.com"));
            sb.Append(PreconnectLink("https://fonts.gstatic.com", true));
            
            var fontsUrl = $"{req.GoogleFontsUrl}&display=swap";
            sb.Append($"""
                <link rel="preload" as="style" href="{fontsUrl}" onload="this.onload=null;this.rel='stylesheet'">
                <noscript><link rel="stylesheet" href="{fontsUrl}"></noscript>
                """);
        }

        if (req.UseMessagePack) sb.Append("<script src=\"https://cdn.jsdelivr.net/npm/@msgpack/msgpack@2.8.0/dist.es5+umd/msgpack.min.js\"></script>");

        if (req.UseTelegram) sb.Append("<script src=\"https://telegram.org/js/telegram-web-app.js\" crossorigin=\"anonymous\" defer></script>");

        if (!string.IsNullOrEmpty(req.GoogleAnalyticsCode)) sb.Append(GoogleAnalyticsScript(req.GoogleAnalyticsCode));
        if (!string.IsNullOrEmpty(req.YandexMetrikaCode)) sb.Append(YandexMetrikaScripts(req.YandexMetrikaCode));

        if (!string.IsNullOrEmpty(req.ThemeColor)) sb.Append($$"""<meta name="theme-color" content="{{req.ThemeColor}}">""");

        if (!req.IsDebug)
        {
            var scopePrefix = string.IsNullOrEmpty(req.ScopeSegment) ? "" : $"/{req.ScopeSegment}";
            sb.Append($"<link rel=\"manifest\" href=\"{scopePrefix}/manifest.json\">");
            sb.Append($"<script src=\"{scopePrefix}/app.js\" defer></script>");
        }

        return sb;
    }

    // Create <link rel="preconnect">
    static string PreconnectLink(string url, bool isCrossorigin = false) => "<link rel=\"preconnect\" href=\"" + url + "\" " + (isCrossorigin ? "crossorigin" : "") + ">";

    // Generates Google Analytics (gtag.js) tracking script for HTML pages
    static string GoogleAnalyticsScript(string googleAnalyticsCode) =>
        string.IsNullOrEmpty(googleAnalyticsCode)
            ? string.Empty
            : $"<script async src=\"https://www.googletagmanager.com/gtag/js?id={googleAnalyticsCode}\"></script>" +
            "<script>" +
            "window.dataLayer = window.dataLayer || [];" +
            "function gtag(){dataLayer.push(arguments);}" +
            "gtag('js', new Date());" +
            $"gtag('config', '{googleAnalyticsCode}');" +
            "</script>";

    // Generates Yandex Metrika (counter) tracking script for HTML pages
    static string YandexMetrikaScripts(string yandexMetrikaCode) =>
        string.IsNullOrEmpty(yandexMetrikaCode)
            ? string.Empty
            : $$"""
            <script type="text/javascript">
                (function(m,e,t,r,i,k,a){
                    m[i]=m[i]||function(){(m[i].a=m[i].a||[]).push(arguments)};
                    m[i].l=1*new Date();
                    for(var j=0;j<document.scripts.length;j++){
                        if(document.scripts[j].src===r){return;}
                    }
                    k=e.createElement(t),
                    a=e.getElementsByTagName(t)[0],
                    k.async=1,
                    k.src=r,
                    a.parentNode.insertBefore(k,a);
                })(window,document,"script",
                "https://mc.yandex.ru/metrika/tag.js?id={{yandexMetrikaCode}}",
                "ym");

                ym({{yandexMetrikaCode}}, "init", {
                    webvisor:true,
                    clickmap:true,
                    trackLinks:true,
                    accurateTrackBounce:true
                });
            </script>
            <noscript>
                <div>
                    <img src="https://mc.yandex.ru/watch/{{yandexMetrikaCode}}"
                        style="position:absolute;left:-9999px;"
                        alt="" />
                </div>
            </noscript>
            """;
}
