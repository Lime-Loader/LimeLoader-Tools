using LimeInteropBuilder;

if (args.Length == 0)
{
    PrintUsage();
    return 1;
}

switch (args[0])
{
    case "generate":
        return await RunGenerateAsync(args[1..]);

    case "dev-fetch-build-deps":
        return await RunDevFetchBuildDepsAsync(args[1..]);

    case "-h":
    case "--help":
        PrintUsage();
        return 0;

    default:
        Console.Error.WriteLine($"Unknown command: {args[0]}");
        PrintUsage();
        return 1;
}

static async Task<int> RunGenerateAsync(string[] args)
{
    var flags = ParseFlags(args);

    if (!flags.TryGetValue("libil2cpp", out var libil2cpp) ||
        !flags.TryGetValue("metadata", out var metadata) ||
        !flags.TryGetValue("unity-version", out var unityVersion) ||
        !flags.TryGetValue("output", out var output))
    {
        Console.Error.WriteLine("Missing required arguments.");
        PrintUsage();
        return 1;
    }

    var projectName = SanitizeIdentifier(flags.GetValueOrDefault("name", "GeneratedMod"));

    var options = new GenerateOptions
    {
        LibIl2Cpp = Path.GetFullPath(libil2cpp),
        Metadata = Path.GetFullPath(metadata),
        UnityVersion = unityVersion,
        OutputDir = Path.GetFullPath(output),
        ProjectName = projectName,
        MelonDataVersion = flags.GetValueOrDefault("melon-data-version", DependencyCache.DefaultVersion),
        ForceRedownload = flags.ContainsKey("force-redownload"),
    };

    return await GenerateCommand.RunAsync(options);
}

static async Task<int> RunDevFetchBuildDepsAsync(string[] args)
{
    var flags = ParseFlags(args);
    var dest = Path.GetFullPath(flags.GetValueOrDefault("dest", Path.Combine(Directory.GetCurrentDirectory(), ".deps", "melon_data")));
    var version = flags.GetValueOrDefault("version", DependencyCache.DefaultVersion);
    var force = flags.ContainsKey("force");

    await DependencyCache.EnsureExtractedAsync(dest, version, force);
    return 0;
}

static Dictionary<string, string> ParseFlags(string[] args)
{
    var flags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i < args.Length; i++)
    {
        var arg = args[i];
        if (!arg.StartsWith("--", StringComparison.Ordinal))
        {
            continue;
        }

        var key = arg[2..];
        if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
        {
            flags[key] = args[++i];
        }
        else
        {
            flags[key] = "true";
        }
    }
    return flags;
}

static string SanitizeIdentifier(string name)
{
    var chars = name.Where(c => char.IsLetterOrDigit(c) || c == '_').ToArray();
    var sanitized = new string(chars);
    if (sanitized.Length == 0 || char.IsDigit(sanitized[0]))
    {
        sanitized = "Mod" + sanitized;
    }
    return sanitized;
}

static void PrintUsage()
{
    Console.WriteLine("""
        LimeInteropBuilder - generates a MelonLoader interop mod project from an il2cpp game.

        Usage:
          limeinteropbuilder generate --libil2cpp <libil2cpp.so> --metadata <global-metadata.dat> --unity-version <e.g. 6000.2.13f1> --output <dir> [options]

        Options:
          --name <name>                 Project/assembly name (default: GeneratedMod)
          --melon-data-version <tag>    LimeLoader release tag to source dependencies from (default: v-1.0.0)
          --force-redownload            Ignore any cached dependency bundle and fetch again

        Other commands:
          limeinteropbuilder dev-fetch-build-deps [--dest <dir>] [--version <tag>] [--force]
              One-time setup for building this tool from source: downloads the dependency
              bundle the Cpp2IlWorker/InteropWorker projects reference at build time.
              Run from the repository root before the first `dotnet build`.
        """);
}
