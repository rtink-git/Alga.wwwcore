namespace Alga.wwwcore;

/// <summary>
/// Optional replacement for the built-in minifier, for build-time or startup use. Implementations must use a stable, versioned cache key.
/// </summary>
public interface IAssetMinifier
{
    string CacheKey { get; }
    AssetMinificationResult Minify(string source, string extension);
}

public readonly record struct AssetMinificationResult(string? Code, string? Error = null)
{
    public bool Succeeded => Error is null && Code is not null;
}

public static class AssetMinification
{
    // Change this whenever the vendored NUglify version or its settings change.
    public const string DefaultCacheKey = "nuglify-1.24.1-alga-v2";
}
