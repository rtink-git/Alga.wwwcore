using System.Xml;
using System.Text;
using System.Globalization;

namespace Alga.wwwcore.Helpers.GoogleMerchantFeed;

public class Builder
{
    private const string Ns = "http://base.google.com/ns/1.0";
    private readonly string _shopTitle;
    private readonly string _shopLink;
    private readonly string _shopDescription;

    private static readonly XmlWriterSettings XmlSettings = new()
    {
        Indent = true,
        Encoding = Encoding.UTF8,
        Async = false,      // синхронный режим быстрее для MemoryStream
        NewLineChars = "\n",
        NewLineHandling = NewLineHandling.Replace
    };

    public Builder(string shopTitle, string shopLink, string shopDescription)
    {
        _shopTitle = shopTitle ?? throw new ArgumentNullException(nameof(shopTitle));
        _shopLink = shopLink ?? throw new ArgumentNullException(nameof(shopLink));
        _shopDescription = shopDescription ?? throw new ArgumentNullException(nameof(shopDescription));
    }

    public MemoryStream GenerateXmlStream(Req req)
    {
        var stream = new MemoryStream();
        try { WriteXml(stream, req); stream.Position = 0; return stream; }
        catch { stream.Dispose(); throw; }
    }

    // Caller owns the destination stream; useful for files and buffered output.
    public void WriteXml(Stream stream, Req req)
    {
        using var w = XmlWriter.Create(stream, XmlSettings);

        // RSS start
        w.WriteStartElement("rss");
        w.WriteAttributeString("version", "2.0");
        w.WriteAttributeString("xmlns", "g", null, Ns);

        w.WriteStartElement("channel");
        w.WriteElementString("title", _shopTitle);
        w.WriteElementString("link", _shopLink);
        w.WriteElementString("description", _shopDescription);

        if (req.Items != null)
        {
            foreach (var item in req.Items)
            {
                w.WriteStartElement("item");

                w.WriteElementString("g", "id", Ns, item.Id);
                w.WriteElementString("g", "title", Ns, item.Title);
                w.WriteElementString("g", "link", Ns, item.Link);

                if (!string.IsNullOrWhiteSpace(item.ItemGroupId)) w.WriteElementString("g", "item_group_id", Ns, item.ItemGroupId);

                if (!string.IsNullOrWhiteSpace(item.Description)) w.WriteElementString("g", "description", Ns, item.Description);

                // if (item.ImageLinks?.Count > 0)
                //     foreach (var j in item.ImageLinks)
                //         if (!string.IsNullOrWhiteSpace(j))
                //             w.WriteElementString("g", "image_link", Ns, j);

                //         if (!string.IsNullOrWhiteSpace(j))
                //             w.WriteElementString("g", "image_link", Ns, j);

                if (!string.IsNullOrWhiteSpace(item.ImageLink))
                    w.WriteElementString("g", "image_link", Ns, item.ImageLink);

                if (item.AdditionalImageLinks?.Count > 0)
                    foreach (var j in item.AdditionalImageLinks)
                        if (!string.IsNullOrWhiteSpace(j))
                            w.WriteElementString("g", "additional_image_link", Ns, j);

                // форматируем цену без лишних аллокаций
                var price = item.Price.ToString("F2", CultureInfo.InvariantCulture) + " " + item.Currency;
                w.WriteElementString("g", "price", Ns, price);

                w.WriteElementString("g", "availability", Ns, item.Availability);
                w.WriteElementString("g", "condition", Ns, item.Condition);

                if (!string.IsNullOrWhiteSpace(item.Brand)) w.WriteElementString("g", "brand", Ns, item.Brand);
                if (!string.IsNullOrWhiteSpace(item.Gtin)) w.WriteElementString("g", "gtin", Ns, item.Gtin);
                if (!string.IsNullOrWhiteSpace(item.Mpn)) w.WriteElementString("g", "mpn", Ns, item.Mpn);
                if (!string.IsNullOrWhiteSpace(item.IdentifierExists)) w.WriteElementString("g", "identifier_exists", Ns, item.IdentifierExists);
                if (!string.IsNullOrWhiteSpace(item.ProductType)) w.WriteElementString("g", "product_type", Ns, item.ProductType);
                if (!string.IsNullOrWhiteSpace(item.GoogleProductCategory)) w.WriteElementString("g", "google_product_category", Ns, item.GoogleProductCategory);

                if (!string.IsNullOrWhiteSpace(item.Color)) w.WriteElementString("g", "color", Ns, item.Color);
                if (!string.IsNullOrWhiteSpace(item.Size)) w.WriteElementString("g", "size", Ns, item.Size);
                if (!string.IsNullOrWhiteSpace(item.SizeSystem)) w.WriteElementString("g", "size_system", Ns, item.SizeSystem);
                if (!string.IsNullOrWhiteSpace(item.Material)) w.WriteElementString("g", "material", Ns, item.Material);
                
                if (item.CustomAttributes != null)
                {
                    foreach (var kv in item.CustomAttributes)
                        w.WriteElementString("g", kv.Key, Ns, kv.Value);
                }

                w.WriteEndElement(); // </item>
            }
        }

        w.WriteEndElement(); // </channel>
        w.WriteEndElement(); // </rss>


    }

    public byte[] GenerateXmlInBytes(Req req)
    {
        using var ms = GenerateXmlStream(req);
        return ms.ToArray();
    }
}