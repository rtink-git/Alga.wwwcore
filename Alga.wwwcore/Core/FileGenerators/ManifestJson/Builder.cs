using System.Text.Json;

namespace Alga.wwwcore.Core.FileGenerators.ManifestJson;

internal sealed class Builder
{
    public void Do(Req req)
    {
        var directory = req.DirectoryPath ?? throw new ArgumentNullException(nameof(req.DirectoryPath));
        var icons = new List<Icon>();
        var screenshots = new List<Screenshot>();
        AddIcon("Icon-192.png", "192x192");
        AddIcon("Icon-512.png", "512x512");
        AddScreenshot("screenshot-vertical.png", "1080x1920", "portrait");
        AddScreenshot("screenshot-horizontal.png", "1920x1080", "landscape");

        var manifest = new ManifestModel
        {
            Id = req.StartUrl,
            Scope = req.Scope,
            StartUrl = req.StartUrl,
            Name = req.Name ?? "",
            ShortName = req.NameShort ?? "",
            Description = req.Description ?? "",
            BackgroundColor = req.BackgroundColor ?? "#FFFFFF",
            ThemeColor = req.ThemeColor ?? "#FFFFFF",
            Icons = icons.ToArray(),
            Screenshots = screenshots.ToArray()
        };
        var json = JsonSerializer.Serialize(manifest, JsonContext.Default.ManifestModel);
        AtomicFile.WriteIfChanged(Path.Combine(directory, "manifest.json"), json);

        string? Asset(string file) => File.Exists(Path.Combine(directory, "Modules", "Total", "content", file))
            ? req.AssetPrefix + "/Modules/Total/content/" + file : null;

        void AddIcon(string file, string size)
        {
            if (Asset(file) is { } src) icons.Add(new Icon { Src = src, Type = "image/png", Sizes = size });
        }
        void AddScreenshot(string file, string size, string orientation)
        {
            if (Asset(file) is { } src)
                screenshots.Add(new Screenshot { Src = src, Type = "image/png", Sizes = size, Platform = "any", Orientation = orientation });
        }
    }
}
