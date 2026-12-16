using Alga.wwwcore;

const string usage = "Alga.wwwcore.AssetTool --wwwroot <path> [--scope <scope>] [--strict]";
if (args.Length == 0 || args.Contains("--help"))
{
    Console.WriteLine(usage);
    return args.Length == 0 ? 2 : 0;
}

try
{
    string? root = null, scope = null;
    var strict = false;
    for (var i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--wwwroot" when i + 1 < args.Length: root = args[++i]; break;
            case "--scope" when i + 1 < args.Length: scope = args[++i]; break;
            case "--strict": strict = true; break;
            default: throw new ArgumentException($"Invalid argument: {args[i]}");
        }
    }
    if (string.IsNullOrWhiteSpace(root)) throw new ArgumentException("--wwwroot is required.");
    var report = AssetCompiler.Prepare(root, scope, strict);
    Console.WriteLine($"Pages: {report.Pages}; minified: {report.Minified}; reused: {report.Reused}; new raw fallback: {report.Raw}");
    if (report.Pages == 0)
    {
        Console.Error.WriteLine("No schemes found. Verify --wwwroot and --scope.");
        return 2;
    }
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    Console.Error.WriteLine(usage);
    return 1;
}
