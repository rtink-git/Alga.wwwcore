using System.Globalization;
using System.Text;
using System.Xml;

namespace Alga.wwwcore.Helpers.YandexEventsFeed;

public sealed class Builder
{
    private readonly string _feedTitle;
    private readonly string _feedLink;
    private readonly string _feedDescription;
    private readonly string _language;
    private readonly int _ttl;
    private readonly string? _company;
    private readonly string? _region;
    private readonly string? _imageUrl;
    private readonly string? _imageTitle;
    private readonly string? _imageLink;

    private const string YandexNs = "http://news.yandex.ru";
    private const string MediaNs = "http://search.yahoo.com/mrss/";
    private static readonly XmlWriterSettings Settings = new()
    {
        Encoding = new UTF8Encoding(false), Indent = false, CloseOutput = false
    };

    public Builder(
        string feedTitle,
        string feedLink,
        string feedDescription,
        string language = "ru",
        int ttl = 60,
        string? company = null,
        string? region = null,
        string? imageUrl = null,
        string? imageTitle = null,
        string? imageLink = null)
    {
        _feedTitle = feedTitle ?? throw new ArgumentNullException(nameof(feedTitle));
        _feedLink = feedLink ?? throw new ArgumentNullException(nameof(feedLink));
        _feedDescription = feedDescription ?? throw new ArgumentNullException(nameof(feedDescription));
        _language = language;
        _ttl = ttl;
        _company = company;
        _region = region;
        _imageUrl = imageUrl;
        _imageTitle = imageTitle;
        _imageLink = imageLink;
    }

    public byte[] GenerateXmlInBytes(Req req)
    {
        using var ms = new MemoryStream();
        WriteXml(ms, req);
        return ms.ToArray();
    }

    public void WriteXml(Stream stream, Req req)
    {
        using var w = XmlWriter.Create(stream, Settings);
        w.WriteStartElement("rss");
        w.WriteAttributeString("version", "2.0");
        w.WriteAttributeString("xmlns", "yandex", null, YandexNs);
        w.WriteAttributeString("xmlns", "media", null, MediaNs);
        w.WriteStartElement("channel");

        Element("title", _feedTitle);
        Element("link", _feedLink);
        Element("description", _feedDescription);
        Element("language", _language);
        Element("ttl", _ttl.ToString(CultureInfo.InvariantCulture));
        Element("lastBuildDate", DateTime.UtcNow.ToString("r", CultureInfo.InvariantCulture));
        Yandex("company", _company);
        Yandex("region", _region);

        if (!string.IsNullOrWhiteSpace(_imageUrl))
        {
            w.WriteStartElement("image");
            Element("url", _imageUrl);
            Element("title", _imageTitle ?? _feedTitle);
            Element("link", _imageLink ?? _feedLink);
            w.WriteEndElement();
        }

        foreach (var item in req.Items)
        {
            w.WriteStartElement("item");
            Element("title", item.Title);
            Element("link", item.Link);
            w.WriteStartElement("guid");
            w.WriteAttributeString("isPermaLink", "true");
            w.WriteString(item.Link);
            w.WriteEndElement();
            Element("pubDate", item.EventDateUtc.ToUniversalTime().ToString("r", CultureInfo.InvariantCulture));
            Element("category", item.EventType);
            Element("description", item.Description);
            Yandex("full-text", item.FullText);
            if (!string.IsNullOrWhiteSpace(item.ImageUrl))
            {
                w.WriteStartElement("media", "content", MediaNs);
                w.WriteAttributeString("url", item.ImageUrl);
                w.WriteAttributeString("type", string.IsNullOrWhiteSpace(item.ImageMimeType) ? "image/jpeg" : item.ImageMimeType);
                w.WriteEndElement();
            }
            if (item.Price.HasValue)
                Yandex("price", item.Price.Value.ToString("F2", CultureInfo.InvariantCulture));
            Yandex("currency", item.Currency);
            w.WriteEndElement();
        }
        w.WriteEndElement();
        w.WriteEndElement();

        void Element(string name, string? value)
        {
            if (!string.IsNullOrEmpty(value)) w.WriteElementString(name, value);
        }
        void Yandex(string name, string? value)
        {
            if (!string.IsNullOrEmpty(value)) w.WriteElementString("yandex", name, YandexNs, value);
        }
    }
}
