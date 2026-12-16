using Alga.wwwcore;
using System.Diagnostics;
using System.IO.Pipelines;

var oldCwd = Directory.GetCurrentDirectory();
var path = Path.Combine(Path.GetTempPath(), "alga-bench-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(Path.Combine(path, "wwwroot", "Pages", "Home"));
try
{
    Directory.SetCurrentDirectory(path);
    File.WriteAllText("wwwroot/Pages/Home/scheme.json", "{\"modules\":[]}");
    File.WriteAllText("wwwroot/Pages/Home/script.js", "export function HomeUIS(){ console.log('home'); }");
    File.WriteAllText("wwwroot/Pages/Home/style.css", ".page{color:black}");
    var settings = new ClientSettings { BaseUrl = "https://moona.example", Name = "MOONA", NameShort = "MOONA", Description = "Shop" };
    Root root;
    for (int i = 0; i < 3; i++)
    {
        var sw = Stopwatch.StartNew();
        root = new Root(settings, false);
        Console.WriteLine($"Production initialization #{i + 1}: {sw.Elapsed.TotalMilliseconds:F2} ms");
    }
    root = new Root(settings, false);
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

    void Run(string name, string? json)
    {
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
            root.WriteHtml(writer, "/Pages/Home", seo, json);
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
