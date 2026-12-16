using Alga.wwwcore;
using System.Diagnostics;
using System.IO.Pipelines;

var oldCwd = Directory.GetCurrentDirectory();
var path = Path.Combine(Path.GetTempPath(), "alga-bench-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(Path.Combine(path, "wwwroot", "Pages", "Home"));
try
{
    Directory.SetCurrentDirectory(path);
    // Several pages sharing realistic-sized modules, so the startup benchmark
    // exercises source caching, minification AND compression instead of only
    // tiny files under the sidecar threshold. No real project files modified.
    Directory.CreateDirectory("wwwroot/Modules/Shared");
    File.WriteAllText("wwwroot/Modules/Shared/script.js",
        "class Shared {\n" + string.Concat(Enumerable.Range(0, 600)
            .Select(i => $"static f{i}(value) {{ return value + {i}; }}\n")) + "}\n");
    File.WriteAllText("wwwroot/Modules/Shared/style.css",
        string.Concat(Enumerable.Range(0, 600)
            .Select(i => $".product-{i} {{ padding: {i % 30}px; color: #c0a264; display: flex; }}\n")));
    for (int i = 0; i < 12; i++)
    {
        var name = i == 0 ? "Home" : $"Page{i}";
        var folder = $"wwwroot/Pages/{name}";
        Directory.CreateDirectory(folder);
        File.WriteAllText(folder + "/scheme.json", """{"modules":["/Modules/Shared"]}""");
        File.WriteAllText(folder + "/script.js", $"export function {name}UIS(){{ console.log(Shared.f{i}(1)); }}");
        File.WriteAllText(folder + "/style.css", $".page-{i}{{color:black}}");
    }
    var settings = new ClientSettings { BaseUrl = "https://moona.example", Name = "MOONA", NameShort = "MOONA", Description = "Shop" };
    Root root;
    for (int i = 0; i < 3; i++)
    {
        var sw = Stopwatch.StartNew();
        root = new Root(settings, false);
        Console.WriteLine($"Production initialization #{i + 1}: {sw.Elapsed.TotalMilliseconds:F2} ms");
    }
    foreach (var suffix in new[] { ".zst", ".br", ".gz" })
    {
        var variants = Directory.GetFiles("wwwroot", "*" + suffix, SearchOption.AllDirectories);
        if (variants.Length == 0) continue;
        long original = variants.Sum(p => new FileInfo(p[..^suffix.Length]).Length);
        long compressed = variants.Sum(p => new FileInfo(p).Length);
        Console.WriteLine($"{suffix}: {variants.Length} variants; {original} → {compressed} B; {100.0 * compressed / original:F1}% of original");
    }
    // Verify the common-cache policy and measure a changed-page startup.
    File.AppendAllText("wwwroot/Pages/Home/script.js", "\n// changed source\n");
    var update = Stopwatch.StartNew();
    root = new Root(settings, false);
    Console.WriteLine($"One page changed: {update.Elapsed.TotalMilliseconds:F2} ms");
    var seo = new SeoPageOptions
    {
        Title = "MOONA Fashion — Sample page", Path = "/uz/ru/shop",
        Description = "Curated designer collections and exclusive editorial content.",
        Lang = "ru", Robot = "index, follow",
        Image = new ImageDto { Url = "https://cdn.moona.example/image.avif", Width = 500, Height = 667 }
    };
    Run("SEO only", null);
    Run("SEO + 10KB model", "{\"text\":\"" + new string('x', 10_240) + "\"}");
    Run("SEO + 100KB model", "{\"text\":\"" + new string('x', 102_400) + "\"}");
    Run("SEO + 100KB UTF-8 model", "{\"text\":\"" + new string('x', 102_400) + "\"}", utf8: true);

    void Run(string name, string? json, bool utf8 = false)
    {
        var utf8Model = utf8 && json is not null ? System.Text.Encoding.UTF8.GetBytes(json) : Array.Empty<byte>();
        var writer = new SinkWriter();
        for (var i = 0; i < 3000; i++) Write();
        const int iterations = 25000;
        for (int trial = 0; trial < 3; trial++)
        {
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            for (var i = 0; i < iterations; i++) Write();
            var elapsed = Stopwatch.GetElapsedTime(start);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
            Console.WriteLine($"{name}, run {trial + 1}: {elapsed.TotalMilliseconds * 1000 / iterations:F2} us/op; {bytes / (double)iterations:F1} B allocated/op; {writer.Written} B output");
        }
        void Write()
        {
            writer.Reset();
            if (utf8) root.WriteHtmlUtf8(writer, "/Pages/Home", seo, utf8Model);
            else root.WriteHtml(writer, "/Pages/Home", seo, json);
        }
    }
}
finally
{
    Directory.SetCurrentDirectory(oldCwd);
    Directory.Delete(path, true);
}

// Reusable in-memory PipeWriter: isolates HTML generation; measures no sockets,
// response compression, database, or ASP.NET middleware.
sealed class SinkWriter : PipeWriter
{
    private byte[] buffer = new byte[256 * 1024];
    public int Written { get; private set; }
    public void Reset() => Written = 0;
    public override void Advance(int bytes) => Written += bytes;
    public override Memory<byte> GetMemory(int sizeHint = 0)
    {
        int needed = Written + Math.Max(sizeHint, 1);
        if (needed > buffer.Length) Array.Resize(ref buffer, Math.Max(needed, buffer.Length * 2));
        return buffer.AsMemory(Written);
    }
    public override Span<byte> GetSpan(int sizeHint = 0) => GetMemory(sizeHint).Span;
    public override void CancelPendingFlush() { }
    public override void Complete(Exception? exception = null) { }
    public override ValueTask<FlushResult> FlushAsync(CancellationToken cancellationToken = default) => new(new FlushResult(false, false));
}
