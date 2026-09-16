using System.Buffers;
using System.Text.Json;
using System.IO.Pipelines;

namespace Alga.wwwcore.Core.UseCases;

public class WriteHtml
{
    private readonly IInitializer _initializer;

    public WriteHtml(IInitializer initializer) => _initializer = initializer;

    public void Do(
        PipeWriter writer,
        string UISName,
        SeoPageOptions seoPageOptions,
        string? pageModelAsJson = null)
    {
        if (!_initializer.Pages.TryGetValue(UISName, out var pageVal)) return;

        if (seoPageOptions is null) return;

        seoPageOptions.UrlCanonical ??= seoPageOptions.Path;

        var htmlCheckSum = GetSerializedLength(seoPageOptions)
                         + (pageModelAsJson?.Length ?? 0);

        if (pageVal.Html is not null && pageVal.HtmlCheckSum == htmlCheckSum)
        {
            writer.Write(pageVal.Html);
            return;
        }

        var reqSeoMetaGenerator = new HtmlGenerator.SeoMetaGenerator.Req
        {
            SeoPageOptions = seoPageOptions,
            Url = _initializer.BaseUrl,
            NameShort = _initializer.AppNameShort,
            TwitterSite = _initializer.AppNameShort
        };

        var req = new HtmlGenerator.PageGenerator.Req
        {
            IsDebug = _initializer.IsDebug,
            PageModelAsJson = pageModelAsJson,
            PageScheme = pageVal,
            PagesModules = _initializer.PagesModules,
            BaseMetaSb = _initializer.BaseMetaHeadHtml,
            SeoMetaReq = reqSeoMetaGenerator
        };

        new HtmlGenerator.PageGenerator.Builder().WriteTo(writer, req);
    }

    private static int GetSerializedLength(SeoPageOptions options)
    {
        // 256–512 обычно хватает для SeoPageOptions.
        // При необходимости ArrayBufferWriter сам увеличит буфер.
        var bufferWriter = new ArrayBufferWriter<byte>(512);

        using var utf8Writer = new Utf8JsonWriter(bufferWriter);
        JsonSerializer.Serialize(
            utf8Writer,
            options,
            SeoPageOptionsJsonContext.Default.SeoPageOptions);

        utf8Writer.Flush();
        return bufferWriter.WrittenCount;
    }
}