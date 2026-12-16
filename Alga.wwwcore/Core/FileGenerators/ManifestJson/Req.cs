namespace Alga.wwwcore.Core.FileGenerators.ManifestJson;

sealed class Req
{
    public string? DirectoryPath { get; set; }
    public string? Version { get; set; }
    public string AssetPrefix { get; set; } = "";
    public string StartUrl { get; set; } = "/";
    public string Scope { get; set; } = "/";
    public string? Name { get; set; }
    public string? NameShort { get; set; }
    public string? Description { get; set; }
    public string? BackgroundColor { get; set; }
    public string? ThemeColor { get; set; }
}

