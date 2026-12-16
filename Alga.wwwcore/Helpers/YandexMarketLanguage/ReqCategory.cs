namespace Alga.wwwcore.Helpers.YandexMarketLanguage;

public sealed class ReqCategory
{
    /// <summary>Unique category ID</summary>
    public required string Id { get; init; } // Guid / long / ...

    /// <summary>Parent category ID (null for root categories)</summary>
    public string? ParentId { get; init; } // Guid / long / ...

    /// <summary>Category name</summary>
    public required string Name { get; init; }
}