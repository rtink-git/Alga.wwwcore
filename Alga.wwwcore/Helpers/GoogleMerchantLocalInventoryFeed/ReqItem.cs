namespace Alga.wwwcore.Helpers.GoogleMerchantLocalInventoryFeed;

public class ReqItem
{
    public required string Id { get; set; }
    public required string StoreCode { get; set; }
    public required string Availability { get; set; } // in_stock / out_of_stock / limited / etc.
    public required decimal Price { get; set; }
    public required string Currency { get; set; }
    public required int Quantity { get; set; }

    public decimal? SalePrice { get; set; }
    public string? SalePriceEffectiveDate { get; set; } // формат: 2024-01-01T00:00:00/2024-01-15T23:59:59

    public string? PickupMethod { get; set; } // buy / reserve / ship_to_store / not_supported
    public string? PickupSla { get; set; }     // same_day / next_day / two_day / ...

    public Dictionary<string, string>? CustomAttributes { get; set; }
}