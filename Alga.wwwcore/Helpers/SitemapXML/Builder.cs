using System.Globalization;
using System.Text;
using System.Xml;

namespace Alga.wwwcore.Helpers.SitemapXML;

public static class Builder
{
    private const string Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
    private const string ImageNs = "http://www.google.com/schemas/sitemap-image/1.1";
    private const string VideoNs = "http://www.google.com/schemas/sitemap-video/1.1";
    private const string ProductNs = "http://www.google.com/schemas/sitemap-products/1.1";
    private const string NewsNs = "http://www.google.com/schemas/sitemap-news/0.9";
    private const string XhtmlNs = "http://www.w3.org/1999/xhtml";
    private static readonly XmlWriterSettings Settings = new()
    {
        Encoding = Encoding.UTF8, Indent = true, CloseOutput = false
    };

    public static string GenerateString(ReqUrlEnumerable req)
    {
        using var stream = GenerateXmlStream(req);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public static string GenerateSitemapIndexString(ReqIndexItemEnumerable req)
    {
        using var stream = new MemoryStream();
        WriteSitemapIndexXml(stream, req);
        stream.Position = 0;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public static MemoryStream GenerateXmlStream(ReqUrlEnumerable req)
    {
        var stream = new MemoryStream();
        try { WriteXml(stream, req); stream.Position = 0; return stream; }
        catch { stream.Dispose(); throw; }
    }

    public static byte[] GenerateBytes(ReqUrlEnumerable req)
    {
        using var stream = GenerateXmlStream(req);
        return stream.ToArray();
    }

    public static byte[] GenerateSitemapIndexBytes(ReqIndexItemEnumerable req)
    {
        using var stream = new MemoryStream();
        WriteSitemapIndexXml(stream, req);
        return stream.ToArray();
    }

    // Streaming avoids building an entire XDocument and retaining all URL nodes.
    public static void WriteSitemapIndexXml(Stream stream, ReqIndexItemEnumerable req)
    {
        using var w = XmlWriter.Create(stream, Settings);
        w.WriteStartElement("sitemapindex", Ns);
        foreach (var i in req.IndexItems)
        {
            if (string.IsNullOrWhiteSpace(i.Loc)) continue;
            w.WriteStartElement("sitemap", Ns);
            w.WriteElementString("loc", Ns, i.Loc);
            if (i.LastMod.HasValue) w.WriteElementString("lastmod", Ns, Date(i.LastMod.Value));
            w.WriteEndElement();
        }
        w.WriteEndElement();
    }

    public static void WriteXml(Stream stream, ReqUrlEnumerable req)
    {
        using var w = XmlWriter.Create(stream, Settings);
        w.WriteStartElement("urlset", Ns);
        w.WriteAttributeString("xmlns", "image", null, ImageNs);
        w.WriteAttributeString("xmlns", "video", null, VideoNs);
        w.WriteAttributeString("xmlns", "product", null, ProductNs);
        w.WriteAttributeString("xmlns", "news", null, NewsNs);
        w.WriteAttributeString("xmlns", "xhtml", null, XhtmlNs);

        foreach (var u in req.Urls)
        {
            if (string.IsNullOrWhiteSpace(u.Loc)) continue;
            w.WriteStartElement("url", Ns);
            w.WriteElementString("loc", Ns, u.Loc);
            if (u.LastMod.HasValue) w.WriteElementString("lastmod", Ns, Date(u.LastMod.Value));
            Element(null, "changefreq", Ns, u.ChangeFreq);
            if (u.Priority.HasValue)
                w.WriteElementString("priority", Ns, u.Priority.Value.ToString("0.0", CultureInfo.InvariantCulture));

            if (u.AlternateUrls is not null)
                foreach (var alt in u.AlternateUrls)
                {
                    w.WriteStartElement("xhtml", "link", XhtmlNs);
                    w.WriteAttributeString("rel", "alternate");
                    w.WriteAttributeString("hreflang", alt.Key);
                    w.WriteAttributeString("href", alt.Value);
                    w.WriteEndElement();
                }

            if (u.Images is not null)
                foreach (var img in u.Images)
                {
                    w.WriteStartElement("image", "image", ImageNs);
                    w.WriteElementString("image", "loc", ImageNs, img.Url);
                    Element("image", "caption", ImageNs, img.Caption);
                    Element("image", "title", ImageNs, img.Title);
                    Element("image", "license", ImageNs, img.License);
                    w.WriteEndElement();
                }

            if (u.Video is { } v)
            {
                w.WriteStartElement("video", "video", VideoNs);
                Element("video", "thumbnail_loc", VideoNs, v.ThumbnailUrl);
                Element("video", "title", VideoNs, v.Title);
                Element("video", "description", VideoNs, v.Description);
                Element("video", "content_loc", VideoNs, v.ContentUrl);
                if (v.PublicationDate.HasValue)
                    w.WriteElementString("video", "publication_date", VideoNs, Date(v.PublicationDate.Value));
                if (v.DurationSeconds.HasValue)
                    w.WriteElementString("video", "duration", VideoNs, v.DurationSeconds.Value.ToString(CultureInfo.InvariantCulture));
                Element("video", "family_friendly", VideoNs, v.FamilyFriendly);
                w.WriteEndElement();
            }

            if (u.News is { } n)
            {
                w.WriteStartElement("news", "news", NewsNs);
                w.WriteStartElement("news", "publication", NewsNs);
                w.WriteElementString("news", "name", NewsNs, n.PublicationName);
                w.WriteElementString("news", "language", NewsNs, n.Language);
                w.WriteEndElement();
                if (n.PublicationDate.HasValue)
                    w.WriteElementString("news", "publication_date", NewsNs, Date(n.PublicationDate.Value));
                w.WriteElementString("news", "title", NewsNs, n.Title);
                w.WriteEndElement();
            }
            w.WriteEndElement();
        }
        w.WriteEndElement();

        void Element(string? prefix, string name, string ns, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value)) w.WriteElementString(prefix, name, ns, value);
        }
    }

    private static string Date(DateTime date) => date.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);
}
