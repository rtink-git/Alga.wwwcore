using System.Collections.Frozen;

namespace Alga.wwwcore.Core.HtmlGenerator.PageCssFile;

public class Req
{
    public required string Version { get; init; }
    public required string Key { get; init; }
    public required SchemesGenerator.PageModel PageModel { get; init; }
    public required FrozenDictionary<string, HashSet<string>> PageModules { get; init; }
    public required string DirectoryPath { get; init; }
    public string? ScopeSegment { get; init; }
    public IAssetMinifier? Minifier { get; init; }
    public string MinifierCacheKey { get; init; } = AssetMinification.DefaultCacheKey;
    public bool RequirePrebuilt { get; init; }
}