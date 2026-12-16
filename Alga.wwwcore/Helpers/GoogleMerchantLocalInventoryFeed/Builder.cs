using System.Xml;
using System.Text;
using System.Globalization;

namespace Alga.wwwcore.Helpers.GoogleMerchantLocalInventoryFeed;

public class Builder
{
    private const string Ns = "http://base.google.com/ns/1.0";

    private static readonly XmlWriterSettings XmlSettings = new()
    {
        Indent = true,
        Encoding = Encoding.UTF8,
        Async = false,      // синхронный режим быстрее для MemoryStream
        NewLineChars = "\n",
        NewLineHandling = NewLineHandling.Replace
    };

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

        w.WriteStartElement("feed");
        w.WriteAttributeString("xmlns", "g", null, Ns);

        if (req.Items != null)
        {
            foreach (var item in req.Items)
            {
                w.WriteStartElement("item");

                w.WriteElementString("g", "id", Ns, item.Id);
                w.WriteElementString("g", "store_code", Ns, item.StoreCode);
                w.WriteElementString("g", "availability", Ns, item.Availability);

                // форматируем цену без лишних аллокаций
                var price = item.Price.ToString("F2", CultureInfo.InvariantCulture) + " " + item.Currency;
                w.WriteElementString("g", "price", Ns, price);

                w.WriteElementString("g", "quantity", Ns, item.Quantity.ToString(CultureInfo.InvariantCulture));

                if (item.SalePrice.HasValue)
                {
                    var salePrice = item.SalePrice.Value.ToString("F2", CultureInfo.InvariantCulture) + " " + item.Currency;
                    w.WriteElementString("g", "sale_price", Ns, salePrice);
                }

                if (!string.IsNullOrWhiteSpace(item.SalePriceEffectiveDate))
                    w.WriteElementString("g", "sale_price_effective_date", Ns, item.SalePriceEffectiveDate);

                if (!string.IsNullOrWhiteSpace(item.PickupMethod))
                    w.WriteElementString("g", "pickup_method", Ns, item.PickupMethod);

                if (!string.IsNullOrWhiteSpace(item.PickupSla))
                    w.WriteElementString("g", "pickup_sla", Ns, item.PickupSla);

                if (item.CustomAttributes != null)
                {
                    foreach (var kv in item.CustomAttributes)
                        w.WriteElementString("g", kv.Key, Ns, kv.Value);
                }

                w.WriteEndElement(); // </item>
            }
        }

        w.WriteEndElement(); // </feed>


    }

    public byte[] GenerateXmlInBytes(Req req)
    {
        using var ms = GenerateXmlStream(req);
        return ms.ToArray();
    }
}