using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;

namespace Alga.wwwcore.Core.FileGenerators;

// Invoked only after the production bundle set has been resolved, never by a
// page request. The same code is used by optional AssetTool prebuilds.
internal static class AssetSidecars
{
    internal static AssetCompressionReport Prepare(IEnumerable<string> assets)
    {
        bool? zstdAvailable = null;
        int created = 0, reused = 0, skipped = 0, unavailable = 0, errors = 0;
        foreach (var path in assets)
        {
            try
            {
                var sourceLength = new FileInfo(path).Length;
                if (sourceLength < 512)
                {
                    skipped += 3;
                    continue;
                }

                PrepareOne(path, sourceLength, ".br");
                PrepareOne(path, sourceLength, ".gz");

                // No process (not even zstd --version) is started on a warm restart
                // where the immutable .zst sidecar already exists.
                var zst = path + ".zst";
                if (AlreadyPrepared(zst)) continue;
                if (zstdAvailable is null)
                {
                    zstdAvailable = HasZstd();
                    if (zstdAvailable == false)
                        Console.Error.WriteLine("[Alga.wwwcore] zstd CLI unavailable. Install zstd to create .zst files; Brotli/Gzip and original assets remain available.");
                }
                if (zstdAvailable == true)
                    PrepareOne(path, sourceLength, ".zst", checkExisting: false);
                else unavailable++;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception)
            {
                errors++;
                Console.Error.WriteLine($"[Alga.wwwcore] Compression preparation skipped for {path}: {error.Message}");
            }
        }
        return new(created, reused, skipped, unavailable, errors);

        bool AlreadyPrepared(string destination)
        {
            var file = new FileInfo(destination);
            if (file.Exists && file.Length > 0)
            {
                reused++;
                return true;
            }
            if (File.Exists(destination + ".alga-skip"))
            {
                skipped++;
                return true;
            }
            return false;
        }

        void PrepareOne(string path, long sourceLength, string suffix, bool checkExisting = true)
        {
            var destination = path + suffix;
            if (checkExisting && AlreadyPrepared(destination)) return;
            var temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                if (suffix == ".zst") CompressZstd(path, temp);
                else Compress(path, temp, brotli: suffix == ".br");
                var length = new FileInfo(temp).Length;
                if (length == 0) throw new IOException($"Empty compression output for {path}");
                if (length >= sourceLength)
                {
                    // The fixed marker contains no source data and prevents
                    // retrying an unfavorable encoding on every initialization.
                    AtomicFile.WriteIfChanged(destination + ".alga-skip", "not-smaller");
                    skipped++;
                    return;
                }
                File.Move(temp, destination, overwrite: true);
                created++;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception)
            {
                errors++;
                Console.Error.WriteLine($"[Alga.wwwcore] Sidecar skipped ({suffix}) for {path}: {error.Message}");
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    Console.Error.WriteLine($"[Alga.wwwcore] Cannot remove temporary sidecar: {error.Message}");
                }
            }
        }
    }

    private static void Compress(string source, string destination, bool brotli)
    {
        using var input = File.OpenRead(source);
        using var output = File.Create(destination);
        using Stream codec = brotli
            ? new BrotliStream(output, CompressionLevel.Optimal)
            : new GZipStream(output, CompressionLevel.Optimal);
        input.CopyTo(codec);
    }

    private static bool HasZstd()
    {
        try
        {
            var info = new ProcessStartInfo("zstd")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            info.ArgumentList.Add("--version");
            using var process = Process.Start(info);
            if (process is null) return false;
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (!WaitForExit(process, 10_000)) return false;
            Task.WhenAll(stdout, stderr).GetAwaiter().GetResult();
            return process.ExitCode == 0;
        }
        catch (Exception error) when (error is Win32Exception or IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            return false;
        }
    }

    private static void CompressZstd(string source, string destination)
    {
        var info = new ProcessStartInfo("zstd")
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        // One thread for both I/O and compression: avoid oversubscribing a
        // small production server, and avoid spinning up a worker per file.
        foreach (var argument in new[] { "-q", "-f", "-6", "--single-thread", "-o", destination, "--", source })
            info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new IOException("Cannot launch zstd");
        var errors = process.StandardError.ReadToEndAsync();
        if (!WaitForExit(process, 120_000)) throw new IOException($"zstd timed out for {source}");
        var message = errors.GetAwaiter().GetResult();
        if (process.ExitCode != 0)
            throw new IOException($"zstd failed for {source}: {message.Trim()}");
    }

    private static bool WaitForExit(Process process, int milliseconds)
    {
        if (process.WaitForExit(milliseconds)) return true;
        try { process.Kill(); process.WaitForExit(5_000); }
        catch (InvalidOperationException) { /* already exited */ }
        catch (Win32Exception) { /* optional compressor: report timeout */ }
        return false;
    }
}
