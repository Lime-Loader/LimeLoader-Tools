namespace LimeInteropBuilder;

public sealed record GenerateOptions
{
    public required string LibIl2Cpp { get; init; }
    public required string Metadata { get; init; }
    public required string UnityVersion { get; init; }
    public required string OutputDir { get; init; }
    public string ProjectName { get; init; } = "GeneratedMod";
    public string MelonDataVersion { get; init; } = DependencyCache.DefaultVersion;
    public bool ForceRedownload { get; init; }
}

public static class GenerateCommand
{
    public static async Task<int> RunAsync(GenerateOptions options)
    {
        if (!File.Exists(options.LibIl2Cpp))
        {
            Console.Error.WriteLine($"libil2cpp binary not found: {options.LibIl2Cpp}");
            return 1;
        }

        if (!File.Exists(options.Metadata))
        {
            Console.Error.WriteLine($"global-metadata.dat not found: {options.Metadata}");
            return 1;
        }

        var cacheDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LimeInteropBuilder", "melon_data", options.MelonDataVersion);

        await DependencyCache.EnsureExtractedAsync(cacheDir, options.MelonDataVersion, options.ForceRedownload);

        var cpp2ilWorker = Path.Combine(AppContext.BaseDirectory, "workers", "Cpp2IlWorker", ProcessRunner.ExecutableName("LimeInteropBuilder.Cpp2IlWorker"));
        var interopWorker = Path.Combine(AppContext.BaseDirectory, "workers", "InteropWorker", ProcessRunner.ExecutableName("LimeInteropBuilder.InteropWorker"));

        if (!File.Exists(cpp2ilWorker) || !File.Exists(interopWorker))
        {
            Console.Error.WriteLine(
                "Worker executables are missing next to this tool (expected under 'workers/'). " +
                "Build or publish the full solution (LimeInteropBuilder.sln) rather than this project alone.");
            return 1;
        }

        var tempRoot = Directory.CreateTempSubdirectory("LimeInteropBuilder-");
        try
        {
            var dummyDllDir = Path.Combine(tempRoot.FullName, "dummydll");
            var interopOutDir = Path.Combine(tempRoot.FullName, "interop");
            Directory.CreateDirectory(dummyDllDir);
            Directory.CreateDirectory(interopOutDir);

            Console.WriteLine("[1/3] Running Cpp2IL...");
            var cpp2ilExit = await ProcessRunner.RunWorkerAsync(cpp2ilWorker,
                [options.LibIl2Cpp, options.Metadata, options.UnityVersion, dummyDllDir]);
            if (cpp2ilExit != 0)
            {
                Console.Error.WriteLine("Cpp2IL stage failed.");
                return cpp2ilExit;
            }

            Console.WriteLine("[2/3] Generating interop assemblies...");
            var interopExit = await ProcessRunner.RunWorkerAsync(interopWorker,
                [options.LibIl2Cpp, dummyDllDir, interopOutDir]);
            if (interopExit != 0)
            {
                Console.Error.WriteLine("Interop generation stage failed.");
                return interopExit;
            }

            Console.WriteLine("[3/3] Scaffolding project...");
            var net8DepsDir = Path.Combine(cacheDir, "net8");
            ProjectScaffolder.Scaffold(options.OutputDir, options.ProjectName, interopOutDir, net8DepsDir);

            Console.WriteLine();
            Console.WriteLine("================================");
            Console.WriteLine("Done.");
            Console.WriteLine($"Project: {Path.Combine(options.OutputDir, options.ProjectName + ".csproj")}");
            Console.WriteLine("================================");
            return 0;
        }
        finally
        {
            try { tempRoot.Delete(recursive: true); } catch { /* best effort cleanup */ }
        }
    }
}
