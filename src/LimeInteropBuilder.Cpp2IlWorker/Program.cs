using AssetRipper.Primitives;
using Cpp2IL.Core;
using Cpp2IL.Core.Api;

// Internal worker process, invoked by LimeInteropBuilder. Not meant to be run directly.
// args: <libil2cppPath> <metadataPath> <unityVersion> <outputDir>

if (args.Length != 4)
{
    Console.Error.WriteLine("Usage: Cpp2IlWorker <libil2cpp> <global-metadata.dat> <unityVersion> <outputDir>");
    return 1;
}

var libil2cppPath = args[0];
var metadataPath = args[1];
var unityVersionString = args[2];
var outputDir = args[3];

try
{
    if (!UnityVersion.TryParse(unityVersionString, out var unityVersion, out _))
    {
        Console.Error.WriteLine($"Could not parse Unity version '{unityVersionString}'.");
        return 1;
    }

    Directory.CreateDirectory(outputDir);

    var pluginsDir = Path.Combine(Path.GetTempPath(), "LimeInteropBuilder", "cpp2il-plugins");
    Directory.CreateDirectory(pluginsDir);

    Console.WriteLine("Initializing Cpp2IL...");
    Cpp2IlApi.Init(pluginsDir);

    Console.WriteLine("Analyzing il2cpp binary + metadata...");
    Cpp2IlApi.InitializeLibCpp2Il(libil2cppPath, metadataPath, unityVersion, allowUserToInputAddresses: false);

    var appContext = Cpp2IlApi.CurrentAppContext
        ?? throw new InvalidOperationException("Cpp2IL did not produce an application context.");

    Console.WriteLine($"Loaded {appContext.Assemblies.Count} assemblies.");

    // Run the attribute-injector processing layer before emitting the dummies. It attaches
    // Cpp2ILInjected.FieldOffsetAttribute (offset per field), plus Address/Token attributes.
    // Without it every field comes out with no offset, and Il2CppInterop's generator then defaults
    // ExtractFieldOffset() to 0 for ALL fields - so blittable structs (Vector3, Quaternion, Color, ...)
    // get every field at [FieldOffset(0)], i.e. x/y/z alias the same 4 bytes and read back as (x,x,x).
    // Processing layers only run when explicitly requested, which is why this was missing.
    Console.WriteLine("Injecting field-offset / address / token attributes...");
    new Cpp2IL.Core.ProcessingLayers.AttributeInjectorProcessingLayer().Process(appContext);

    var format = OutputFormatRegistry.GetFormat("dummydll")
        ?? throw new InvalidOperationException("dummydll output format is not registered.");

    Console.WriteLine("Writing dummy assemblies...");
    format.DoOutput(appContext, outputDir);

    var generated = Directory.GetFiles(outputDir, "*.dll", SearchOption.AllDirectories).Length;
    Console.WriteLine($"Done. Generated {generated} dummy assemblies in {outputDir}");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Cpp2IlWorker failed: {ex}");
    return 1;
}
