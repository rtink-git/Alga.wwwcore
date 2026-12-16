using System.IO.Pipelines;
using System.Net;
using System.Text;
using System.Text.Json;
using Alga.wwwcore.Core.SchemesGenerator;

namespace Alga.wwwcore.Core.HtmlGenerator.PageGenerator;

internal sealed class Builder
{
    // The static HTML fragments are encoded once per Root, not on every request.
    internal sealed record PreparedPage(byte[] Hints, byte[] Assets);

    internal static PreparedPage Prepare(PageModel page, IReadOnlyDictionary<string, HashSet<string>> modules, bool debug)
    {
        var sb = new StringBuilder();
        var hints = new StringBuilder();
        var discovery = debug ? sb : hints;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (debug)
        {
            foreach (var module in page.modules ?? [])
            {
                if (!modules.TryGetValue(module, out var files)) continue;
                foreach (var file in files)
                {
                    if (!seen.Add(file)) continue;
                    if (file.EndsWith(".css", StringComparison.OrdinalIgnoreCase)) Link(file);
                    else if (file.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                        sb.Append("<script src=\"").Append(WebUtility.HtmlEncode(file)).Append("\" defer></script>");
                }
            }
        }

        if (page.Styles is not null)
        {
            foreach (var style in page.Styles)
                if (seen.Add(style)) Link(style);
        }
        else if (!string.IsNullOrWhiteSpace(page.style) && seen.Add(page.style)) Link(page.style);

        if (!string.IsNullOrWhiteSpace(page.script))
        {
            // Use the directory name, including a page immediately under wwwroot.
            var path = page.script;
            var slash = path.LastIndexOf('/');
            var directory = slash < 0 ? "" : path[..slash].TrimEnd('/');
            var name = page.EntryName ?? directory[(directory.LastIndexOf('/') + 1)..] + "UIS";
            // String-literal export names also handle non-identifier directory names.
            // Namespace access avoids injecting an identifier or quote from a path.
            discovery.Append("<link rel=\"modulepreload\" href=\"").Append(WebUtility.HtmlEncode(path)).Append("\">");
            sb.Append("<script type=\"module\">import * as page from \"")
                .Append(JsonEncodedText.Encode(path))
                .Append("\"; const run = page[\"")
                .Append(JsonEncodedText.Encode(name))
                .Append("\"]; run();</script>");
        }
        return new PreparedPage(Encoding.UTF8.GetBytes(hints.ToString()), Encoding.UTF8.GetBytes(sb.ToString()));

        void Link(string url)
        {
            var escaped = WebUtility.HtmlEncode(url);
            if (!debug)
                hints.Append("<link rel=\"preload\" as=\"style\" href=\"").Append(escaped).Append("\">");
            // Keep actual stylesheet position: Google Fonts, cascade order and
            // synchronous analytics scripts retain their old semantics.
            sb.Append("<link rel=\"stylesheet\" href=\"").Append(escaped).Append("\">");
        }
    }

    internal static void WriteTo(PipeWriter writer, PreparedPage page, byte[] documentHead, byte[] baseMeta, byte[] bodyStart,
        SeoPageOptions seo, Uri? baseUri, string baseUrl, string appName, string? twitterSite, string? pageModelAsJson)
    {
        var w = new Utf8HtmlWriter(writer);
        WriteHead(w, writer, page, documentHead, baseMeta, seo, baseUri, baseUrl, appName, twitterSite);
        if (!string.IsNullOrEmpty(pageModelAsJson))
        {
            w.Write("<script id=\"page-model\" type=\"application/json\">"u8);
            w.Json(pageModelAsJson);
            w.Write("</script>"u8);
        }
        WriteEnd(w, bodyStart);
    }

    internal static void WriteUtf8To(PipeWriter writer, PreparedPage page, byte[] documentHead, byte[] baseMeta, byte[] bodyStart,
        SeoPageOptions seo, Uri? baseUri, string baseUrl, string appName, string? twitterSite, ReadOnlySpan<byte> pageModelAsUtf8Json)
    {
        var w = new Utf8HtmlWriter(writer);
        WriteHead(w, writer, page, documentHead, baseMeta, seo, baseUri, baseUrl, appName, twitterSite);
        if (!pageModelAsUtf8Json.IsEmpty)
        {
            w.Write("<script id=\"page-model\" type=\"application/json\">"u8);
            w.Json(pageModelAsUtf8Json);
            w.Write("</script>"u8);
        }
        WriteEnd(w, bodyStart);
    }

    private static void WriteHead(Utf8HtmlWriter w, PipeWriter writer, PreparedPage page, byte[] documentHead,
        byte[] baseMeta, SeoPageOptions seo, Uri? baseUri, string baseUrl, string appName, string? twitterSite)
    {
        w.Write("<!DOCTYPE html><html lang=\""u8);
        w.Html(string.IsNullOrWhiteSpace(seo.Lang) ? "en" : seo.Lang);
        w.Write("\"><head>"u8);
        w.Write(documentHead);
        w.Write(page.Hints);
        w.Write(baseMeta);
        SeoMetaGenerator.Builder.Write(seo, baseUri, baseUrl, appName, twitterSite, writer);
        // Execution and stylesheet cascade stay after existing metadata; only discovery moves.
        w.Write(page.Assets);
    }

    private static void WriteEnd(Utf8HtmlWriter w, byte[] bodyStart)
    {
        w.Write("</head><body>"u8);
        w.Write(bodyStart);
        w.Write("</body></html>"u8);
    }
}
