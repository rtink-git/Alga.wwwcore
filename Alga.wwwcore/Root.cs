using System.IO.Pipelines;

namespace Alga.wwwcore;

public sealed class Root
{
    public ClientSettings ClientSettings;
    private readonly Core.UseCases.WriteHtml _htmlWriter;

    public Root(ClientSettings clientSettings, bool isDebug)
    {
        ArgumentNullException.ThrowIfNull(clientSettings);
        ClientSettings = clientSettings;
        // Publish an entirely initialized, immutable rendering plan to all requests.
        _htmlWriter = new Core.UseCases.WriteHtml(new Core.Initializer(clientSettings, isDebug));
    }

    public void WriteHtml(PipeWriter writer, string UISName, SeoPageOptions seoPageOptions, string? pageModelAsJson = null)
        => _htmlWriter.Do(writer, UISName, seoPageOptions, pageModelAsJson);

    // Allows HTTP endpoints to return 404 instead of silently sending an empty body.
    public bool TryWriteHtml(PipeWriter writer, string UISName, SeoPageOptions seoPageOptions, string? pageModelAsJson = null)
        => _htmlWriter.TryDo(writer, UISName, seoPageOptions, pageModelAsJson);

    /// <summary>Writes an already serialized, valid UTF-8 JSON model without a UTF-16 round trip.</summary>
    public void WriteHtmlUtf8(PipeWriter writer, string UISName, SeoPageOptions seoPageOptions,
        ReadOnlySpan<byte> pageModelAsUtf8Json)
        => _htmlWriter.TryDoUtf8(writer, UISName, seoPageOptions, pageModelAsUtf8Json);

    public bool TryWriteHtmlUtf8(PipeWriter writer, string UISName, SeoPageOptions seoPageOptions,
        ReadOnlySpan<byte> pageModelAsUtf8Json)
        => _htmlWriter.TryDoUtf8(writer, UISName, seoPageOptions, pageModelAsUtf8Json);
}
