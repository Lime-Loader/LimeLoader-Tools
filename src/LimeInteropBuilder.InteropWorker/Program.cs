using AsmResolver.DotNet;
using AsmResolver.DotNet.Serialized;
using Il2CppInterop.Generator;
using Il2CppInterop.Generator.Runners;

// Internal worker process, invoked by LimeInteropBuilder. Not meant to be run directly.
// args: <libil2cppPath> <dummyDllDir> <outputDir>

if (args.Length != 3)
{
    Console.Error.WriteLine("Usage: InteropWorker <libil2cpp> <dummyDllDir> <outputDir>");
    return 1;
}

var libil2cppPath = args[0];
var dummyDllDir = args[1];
var outputDir = args[2];

try
{
    Directory.CreateDirectory(outputDir);

    var resolver = new ModuleResolver();

    var assemblies = Directory
        .GetFiles(dummyDllDir, "*.dll", SearchOption.TopDirectoryOnly)
        .Select(file =>
        {
            Console.WriteLine($"Loading {Path.GetFileName(file)}");

            var module = ModuleDefinition.FromFile(
                file,
                new ModuleReaderParameters { ModuleResolver = resolver });

            resolver.Add(module);
            return module.Assembly!;
        })
        .ToList();

    Console.WriteLine($"Loaded {assemblies.Count} assemblies.");

    var options = new GeneratorOptions
    {
        GameAssemblyPath = libil2cppPath,
        Source = assemblies,
        OutputDir = outputDir,
        Parallel = true,
        Il2CppPrefixMode = GeneratorOptions.PrefixMode.OptOut
    };

    Console.WriteLine("Generating interop assemblies...");

    using var generator = Il2CppInteropGenerator.Create(options);
    generator.AddInteropAssemblyGenerator();
    generator.Run();

    var generated = Directory.GetFiles(outputDir, "*.dll", SearchOption.TopDirectoryOnly).Length;
    Console.WriteLine($"Done. Generated {generated} interop assemblies in {outputDir}");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"InteropWorker failed: {ex}");
    return 1;
}

sealed class ModuleResolver : INetModuleResolver
{
    private readonly Dictionary<string, ModuleDefinition> modules = new();

    public void Add(ModuleDefinition module) => modules[module.Name!] = module;

    public ModuleDefinition? Resolve(string name)
    {
        modules.TryGetValue(name, out var result);
        return result;
    }

    public void Dispose() => modules.Clear();
}
