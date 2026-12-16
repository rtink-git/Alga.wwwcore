using System.IO.Pipelines;

namespace Alga.wwwcore.Core.HtmlGenerator.SeoMetaGenerator;

internal static class Builder
{
    public static void Write(SeoPageOptions spo, Uri? origin, string baseUrl, string appName, string? twitterSite, PipeWriter writer)
    {
        var w = new Utf8HtmlWriter(writer);
        var canonical = ResolveUrl(origin, spo.UrlCanonical ?? spo.Path);
        var pageUrl = canonical ?? (spo.UrlCanonical is null ? null : ResolveUrl(origin, spo.Path)) ?? baseUrl;
        var imageUrl = ResolveUrl(origin, spo.Image?.Url);

        Meta(w, "robots"u8, spo.Robot);
        if (canonical is not null)
        {
            w.Write("<link rel=\"canonical\" href=\""u8);
            w.Html(canonical);
            w.Write("\">"u8);
        }

        if (spo.Alternates is not null)
            foreach (var alternate in spo.Alternates)
            {
                if (alternate is null || string.IsNullOrWhiteSpace(alternate.Language) ||
                    !Uri.TryCreate(alternate.Url, UriKind.Absolute, out var uri) ||
                    uri.Scheme is not ("https" or "http")) continue;
                w.Write("<link rel=\"alternate\" hreflang=\""u8);
                w.Html(alternate.Language);
                w.Write("\" href=\""u8);
                w.Html(alternate.Url);
                w.Write("\">"u8);
            }

        w.Write("<title>"u8);
        w.Html(spo.Title);
        w.Write("</title>"u8);
        Meta(w, "description"u8, spo.Description);
        Icon(w, 32, spo.Icon32, "icon"u8);
        Icon(w, 180, spo.Icon180, "apple-touch-icon"u8);
        Icon(w, 192, spo.Icon192, "icon"u8);

        Meta(w, "og:type"u8, spo.TypeOg, true);
        Meta(w, "og:url"u8, pageUrl, true);
        Meta(w, "og:title"u8, spo.Title, true);
        Meta(w, "og:description"u8, spo.Description, true);
        Meta(w, "og:site_name"u8, appName, true);
        // Open Graph locale expects a language_TERRITORY; do not invent regions.
        if (spo.Lang is { Length: 5 } locale && (locale[2] == '-' || locale[2] == '_'))
            Meta(w, "og:locale"u8, locale.Replace('-', '_'), true);

        if (spo.ItemPrice.HasValue)
            NumericProperty(w, "product:price:amount"u8, spo.ItemPrice.Value);
        Meta(w, "product:price:currency"u8, spo.ItemCurrency, true);
        Meta(w, "product:availability"u8, spo.ItemAvailability, true);

        if (imageUrl is not null && spo.Image is not null)
        {
            Meta(w, "og:image"u8, imageUrl, true);
            Meta(w, "og:image:type"u8, spo.Image.EncodingFormat, true);
            Meta(w, "og:image:alt"u8, spo.Title, true);
            if (spo.Image.Width > 0) NumericProperty(w, "og:image:width"u8, spo.Image.Width.Value);
            if (spo.Image.Height > 0) NumericProperty(w, "og:image:height"u8, spo.Image.Height.Value);
        }

        Meta(w, "twitter:card"u8, imageUrl is null ? "summary" : "summary_large_image");
        Meta(w, "twitter:url"u8, pageUrl);
        Meta(w, "twitter:title"u8, spo.Title);
        Meta(w, "twitter:description"u8, spo.Description);
        Meta(w, "twitter:site"u8, twitterSite);
        if (imageUrl is not null && spo.Image is not null)
        {
            Meta(w, "twitter:image"u8, imageUrl);
            Meta(w, "twitter:image:alt"u8, spo.Title);
        }

        if (!string.IsNullOrWhiteSpace(spo.SchemaOrgsJson))
        {
            w.Write("<script type=\"application/ld+json\">"u8);
            w.Json(spo.SchemaOrgsJson);
            w.Write("</script>"u8);
        }
    }

    private static string? ResolveUrl(Uri? origin, string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        // Uri handles root-relative, protocol-relative and absolute URLs uniformly.
        if (origin is not null && Uri.TryCreate(origin, url, out var resolved) &&
            resolved.Scheme is "http" or "https") return resolved.AbsoluteUri;
        if (Uri.TryCreate(url, UriKind.Absolute, out var absolute) &&
            absolute.Scheme is "http" or "https") return absolute.AbsoluteUri;
        return null;
    }

    private static void Meta(Utf8HtmlWriter w, ReadOnlySpan<byte> name, string? value, bool property = false)
    {
        if (string.IsNullOrEmpty(value)) return;
        if (property) w.Write("<meta property=\""u8); else w.Write("<meta name=\""u8);
        w.Write(name);
        w.Write("\" content=\""u8);
        w.Html(value);
        w.Write("\">"u8);
    }

    private static void NumericProperty(Utf8HtmlWriter w, ReadOnlySpan<byte> name, int value)
    {
        w.Write("<meta property=\""u8);
        w.Write(name);
        w.Write("\" content=\""u8);
        w.Invariant(value);
        w.Write("\">"u8);
    }

    private static void NumericProperty(Utf8HtmlWriter w, ReadOnlySpan<byte> name, decimal value)
    {
        w.Write("<meta property=\""u8);
        w.Write(name);
        w.Write("\" content=\""u8);
        w.Invariant(value);
        w.Write("\">"u8);
    }

    private static void Icon(Utf8HtmlWriter w, int size, ImageDto? icon, ReadOnlySpan<byte> rel)
    {
        if (string.IsNullOrWhiteSpace(icon?.Url)) return;
        w.Write("<link rel=\""u8);
        w.Write(rel);
        w.Write("\" href=\""u8);
        w.Html(icon.Url);
        w.Write("\" sizes=\""u8);
        switch (size)
        {
            case 32: w.Write("32x32"u8); break;
            case 180: w.Write("180x180"u8); break;
            default: w.Write("192x192"u8); break;
        }
        w.Write("\""u8);
        if (!string.IsNullOrWhiteSpace(icon.EncodingFormat))
        {
            w.Write(" type=\""u8);
            w.Html(icon.EncodingFormat);
            w.Write("\""u8);
        }
        w.Write(">"u8);
    }
}
