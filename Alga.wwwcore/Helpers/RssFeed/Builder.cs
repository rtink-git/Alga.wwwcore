using System.Xml;
using System.Text;
using System.Globalization;

namespace Alga.wwwcore.Helpers.RssFeed;

public class Builder
{
    private readonly string _feedTitle;
    private readonly string _feedLink;
    private readonly string _feedDescription;

    private static readonly XmlWriterSettings XmlSettings = new()
    {
        Indent = true,
        Encoding = Encoding.UTF8,
        Async = false
    };

    public Builder(string feedTitle, string feedLink, string feedDescription)
    {
        _feedTitle = feedTitle ?? throw new ArgumentNullException(nameof(feedTitle));
        _feedLink = feedLink ?? throw new ArgumentNullException(nameof(feedLink));
        _feedDescription = feedDescription ?? throw new ArgumentNullException(nameof(feedDescription));
    }

    public MemoryStream GenerateXmlStream(Req req)
    {
        var stream = new MemoryStream();
        try { WriteXml(stream, req); stream.Position = 0; return stream; }
        catch { stream.Dispose(); throw; }
    }

    public void WriteXml(Stream stream, Req req)
    {
        using var w = XmlWriter.Create(stream, XmlSettings);

        w.WriteStartElement(null, "rss", null);
        w.WriteAttributeString(null, "version", null, "2.0");

        w.WriteStartElement(null, "channel", null);

        w.WriteElementString(null, "title", null, _feedTitle);
        w.WriteElementString(null, "link", null, _feedLink);
        w.WriteElementString(null, "description", null, _feedDescription);
        w.WriteElementString(null, "lastBuildDate", null, DateTime.UtcNow.ToString("r", CultureInfo.InvariantCulture)); // RFC822

        foreach (var item in req.ReqItems)
        {
            w.WriteStartElement(null, "item", null);

            w.WriteElementString(null, "title", null, item.Title);
            w.WriteElementString(null, "link", null, item.Link);

            if (!string.IsNullOrWhiteSpace(item.Description))
                w.WriteElementString(null, "description", null, item.Description);

            if (!string.IsNullOrWhiteSpace(item.Author))
                w.WriteElementString(null, "author", null, item.Author);

            if (!string.IsNullOrWhiteSpace(item.Guid))
            {
                w.WriteStartElement(null, "guid", null);
                if (item.GuidIsPermaLink.HasValue)
                    w.WriteAttributeString(null, "isPermaLink", null, item.GuidIsPermaLink.Value ? "true" : "false");
                w.WriteString(item.Guid);
                w.WriteEndElement();
            }

            if (item.PublicationDate.HasValue)
                w.WriteElementString(null, "pubDate", null, item.PublicationDate.Value.ToUniversalTime().ToString("r", CultureInfo.InvariantCulture));

            if (item.UpdatedDate.HasValue)
                w.WriteElementString(null, "updated", null, item.UpdatedDate.Value.ToUniversalTime().ToString("r", CultureInfo.InvariantCulture));

            // Категории
            if (item.Categories != null)
            {
                foreach (var cat in item.Categories)
                    w.WriteElementString(null, "category", null, cat);
            }

            // Тип контента
            if (!string.IsNullOrWhiteSpace(item.Type))
                w.WriteElementString(null, "category", null, item.Type);

            // Изображение/медиа
            if (!string.IsNullOrWhiteSpace(item.ImageUrl) && item.ImageLengthBytes is >= 0)
            {
                w.WriteStartElement(null, "enclosure", null);
                w.WriteAttributeString(null, "url", null, item.ImageUrl);

                // Используем MIME из модели или по умолчанию image/jpeg
                var mimeType = string.IsNullOrWhiteSpace(item.ImageMimeType) ? "image/jpeg" : item.ImageMimeType;
                w.WriteAttributeString(null, "type", null, mimeType);
                w.WriteAttributeString("length", item.ImageLengthBytes.Value.ToString(CultureInfo.InvariantCulture));

                w.WriteEndElement();
            }

            else if (!string.IsNullOrWhiteSpace(item.ImageUrl))
            {
                const string mediaNs = "http://search.yahoo.com/mrss/";
                w.WriteStartElement("media", "content", mediaNs);
                w.WriteAttributeString("url", item.ImageUrl);
                w.WriteAttributeString("type", string.IsNullOrWhiteSpace(item.ImageMimeType) ? "image/jpeg" : item.ImageMimeType);
                w.WriteEndElement();
            }

            if (item.Price.HasValue)
                w.WriteElementString(null, "price", null, item.Price.Value.ToString("F2", CultureInfo.InvariantCulture));
            if (!string.IsNullOrWhiteSpace(item.Currency))
                w.WriteElementString(null, "currency", null, item.Currency);

            if (item.CustomElements != null)
            {
                foreach (var kv in item.CustomElements)
                    w.WriteElementString(null, kv.Key, null, kv.Value);
            }

            w.WriteEndElement(); // </item>
        }

        w.WriteEndElement(); // </channel>
        w.WriteEndElement(); // </rss>

    }

    public byte[] GenerateXmlInBytes(Req req)
    {
        using var stream = GenerateXmlStream(req);
        return stream.ToArray();
    }

    // Compatibility wrappers: MemoryStream operations do not need async IO.
    public Task<MemoryStream> GenerateXmlStreamAsync(Req req)
    {
        try { return Task.FromResult(GenerateXmlStream(req)); }
        catch (Exception ex) { return Task.FromException<MemoryStream>(ex); }
    }

    public Task<byte[]> GenerateXmlInBytesAsync(Req req)
    {
        try { return Task.FromResult(GenerateXmlInBytes(req)); }
        catch (Exception ex) { return Task.FromException<byte[]>(ex); }
    }
}
