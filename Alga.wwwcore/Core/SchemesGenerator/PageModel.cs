namespace Alga.wwwcore.Core.SchemesGenerator;

public sealed class PageModel
{
    public string? script { get; set; }
    public string? style { get; set; }
    public List<string>? modules { get; set; } // if dir - мы ищем внутри script.js & style.css, также вы можете определить просто относительный путь к файлам коммпонентов внутри wwwroot, например: /Modules/HeaderBox/script.js 
    internal string? EntryName { get; set; }
    internal IReadOnlyList<string>? Styles { get; set; }
    internal string? AssetGeneration { get; set; }
    // Legacy properties retained for source compatibility; no longer used for rendering.
    [System.Text.Json.Serialization.JsonIgnore]
    public byte[]? Html { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public int HtmlCheckSum { get; set; } = 0;
}