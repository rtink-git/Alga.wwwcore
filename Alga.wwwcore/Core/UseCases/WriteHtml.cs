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
    private readonly byte[] _baseMeta;
    private readonly byte[] _bodyStart;

    public WriteHtml(IInitializer initializer)
    {
        _baseUrl = initializer.BaseUrl;
        _baseUri = Uri.TryCreate(_baseUrl, UriKind.Absolute, out var origin) ? origin : null;
        _appName = initializer.AppNameShort;
        _twitterSite = initializer.AppTwitterSite;
        _baseMeta = Encoding.UTF8.GetBytes(initializer.BaseMetaHeadHtml.ToString());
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
        PageBuilder.WriteTo(writer, page, _baseMeta, _bodyStart, seoPageOptions,
            _baseUri, _baseUrl, _appName, _twitterSite, pageModelAsJson);
        return true;
    }
}
