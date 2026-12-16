namespace Alga.wwwcore;

public sealed class ClientSettings
{
    public string? WwwrootScope { get; set; }
    // Optional absolute path (e.g. IWebHostEnvironment.WebRootPath).
    public string? WwwrootPath { get; set; }

    // Default: use the built-in minifier on a cache miss during production startup.
    // For faster deployment, prebuild then set RequirePrebuiltAssets=true.
    // To disable built-in minification, set MinifyAssets=false.
    public bool MinifyAssets { get; set; } = true;
    // Optional custom minifier; requires an explicitly matching cache key.
    public IAssetMinifier? AssetMinifier { get; set; }
    public string AssetMinifierCacheKey { get; set; } = AssetMinification.DefaultCacheKey;
    public bool RequirePrebuiltAssets { get; set; }

    
    // The base URL of the application depending on the build mode.
    // Example: "https://localhost:1234" (for dev) or "https://example.com" (for prod).
    public string BaseUrl { get; set; } = null!; // required

    // The full name of the application. Example: "My Awesome App".
    public string Name { get; set; } = null!; // required

    // Short name or abbreviation of the app. Example: "AwesomeApp".
    public string NameShort { get; set; } = null!; // required

    // Brief description of the app. Can be used in meta tags, tooltips, etc.
    public string Description { get; set; } = null!; // required

    // The color used for background while app loads (for PWAs).
    // Example: "#FFFFFF" for white or "#000000" for black.
    public string BackgroundColor { get; set; } = "#FFFFFF";

    // Primary theme color for browser UI (used in manifest and meta).
    public string ThemeColor { get; set; } = "#FFFFFF";

    // List of domains to preconnect for faster resource loading.
    // Example: { "api.example.com", "cdn.example.com" }
    public string[]? PreconnectUrls { get; set; }

    // Reserved: the current service worker has no offline cache.
    // Example: ["/index.html", "/app.js", "/style.css"]
    public string[]? CacheUrls { get; set; }

    public bool UseTelegram { get; set; }

    public bool UseMessagePack { get; set; }

    // https://www.bing.com/webmasters
    public string? BingSiteVerification { get; set; }

    // Twitter handle for metadata. Example: "@example".
    public string? TwitterSite { get; set; }

    // Webmaster yandex: https://webmaster.yandex.kz/
    public string? YandexVerificationCode { get; set; }

    // Yandex Metrika tracking ID. Example: "12345678".
    public string? YandexMetrikaCode { get; set; }

    // Google Analytics tracking ID. Example: "G-XXXXXXX".
    public string? GoogleAnalyticsCode { get; set; }

    // Google Tag Manager tracking ID. Example: "GTM-XXXXXXX".
    public string? GoogleTagmanagerCode { get; set; }

    // Google Fonts CSS URL. Example: "https://fonts.googleapis.com/css2?family=Roboto&display=swap"
    public string? GoogleFontsUrl { get; set; }

    // https://search.google.com/
    public string? GoogleSiteVerification { get; set; }

    // Resource scope is not necessarily the application's route scope.
    public string PwaStartUrl { get; set; } = "/";
    public string PwaScope { get; set; } = "/";
    // Null uses the service worker script directory. A broader scope requires the
    // HTTP Service-Worker-Allowed header on the worker script.
    public string? ServiceWorkerScope { get; set; }

    // Reserved: the current service worker has no offline fallback.
    // Example: "/offline"
    public string? OfflinePageUrlPath { get; set; }

}
