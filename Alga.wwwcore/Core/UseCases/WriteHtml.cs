using System.Collections.Frozen;
using System.IO.Pipelines;
using System.Text;
using PageBuilder = Alga.wwwcore.Core.HtmlGenerator.PageGenerator.Builder;

namespace Alga.wwwcore.Core.UseCases;

public class WriteHtml
{
    private readonly Uri? _baseUri;
    private readonly string _baseUrl;
    private readonly string _appName;
    private readonly string? _twitterSite;
    private readonly FrozenDictionary<string, PageBuilder.PreparedPage> _pages;
    private readonly byte[] _documentHead;
    private readonly byte[] _baseMeta;
    private readonly byte[] _bodyStart;

    public WriteHtml(IInitializer initializer)
    {
        _baseUrl = initializer.BaseUrl;
        _baseUri = Uri.TryCreate(_baseUrl, UriKind.Absolute, out var origin) ? origin : null;
        _appName = initializer.AppNameShort;
        _twitterSite = initializer.AppTwitterSite;
        var baseMeta = initializer.BaseMetaHeadHtml.ToString();
        var prefix = HtmlGenerator.BaseMetaGenerator.Builder.DocumentHead;
        if (baseMeta.StartsWith(prefix, StringComparison.Ordinal))
        {
            _documentHead = Encoding.UTF8.GetBytes(prefix);
            _baseMeta = Encoding.UTF8.GetBytes(baseMeta.AsSpan(prefix.Length).ToString());
        }
        else
        {
            // Preserve custom IInitializer markup before any resource hints.
            _documentHead = Encoding.UTF8.GetBytes(baseMeta);
            _baseMeta = [];
        }
        _bodyStart = Encoding.UTF8.GetBytes(initializer.BaseBodyStartHtml);
        _pages = initializer.Pages.ToFrozenDictionary(
            p => p.Key,
            p => PageBuilder.Prepare(p.Value, initializer.PagesModules, initializer.IsDebug),
            StringComparer.Ordinal);
    }

    public void Do(PipeWriter writer, string UISName, SeoPageOptions seoPageOptions, string? pageModelAsJson = null)
        => TryDo(writer, UISName, seoPageOptions, pageModelAsJson);

    public bool TryDo(PipeWriter writer, string UISName, SeoPageOptions seoPageOptions, string? pageModelAsJson = null)
    {
        if (seoPageOptions is null || !_pages.TryGetValue(UISName, out var page)) return false;
        // Never cache personalized HTML by length (collision) or mutate caller-owned SEO.
        PageBuilder.WriteTo(writer, page, _documentHead, _baseMeta, _bodyStart, seoPageOptions,
            _baseUri, _baseUrl, _appName, _twitterSite, pageModelAsJson);
        return true;
    }

    public bool TryDoUtf8(PipeWriter writer, string UISName, SeoPageOptions seoPageOptions,
        ReadOnlySpan<byte> pageModelAsUtf8Json)
    {
        if (seoPageOptions is null || !_pages.TryGetValue(UISName, out var page)) return false;
        PageBuilder.WriteUtf8To(writer, page, _documentHead, _baseMeta, _bodyStart, seoPageOptions,
            _baseUri, _baseUrl, _appName, _twitterSite, pageModelAsUtf8Json);
        return true;
    }
}
