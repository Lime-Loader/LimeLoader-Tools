using System.IO.Compression;

namespace LimeInteropBuilder;

/// <summary>
/// Downloads and caches the subset of the LimeLoader release bundle (melon_data.zip)
/// that this tool needs: the Il2CppAssemblyGenerator libraries (Cpp2IL.Core +
/// Il2CppInterop.Generator's matching AsmResolver build) and the net8 MelonLoader
/// runtime, which generated mod projects reference. Both build-time (dev-fetch-build-deps)
/// and run-time (generate) flows share this logic; only the destination differs.
/// </summary>
public static class DependencyCache
{
    public const string DefaultVersion = "v-1.0.0";

    private const string Cpp2IlPrefix = "MelonLoader/Dependencies/Il2CppAssemblyGenerator/";
    private const string Net8Prefix = "MelonLoader/net8/";

    public static async Task<string> EnsureExtractedAsync(string destDir, string version = DefaultVersion, bool forceRedownload = false)
    {
        var markerFile = Path.Combine(destDir, ".complete");
        if (!forceRedownload && File.Exists(markerFile) && await File.ReadAllTextAsync(markerFile) == version)
        {
            Console.WriteLine($"Using cached dependencies at {destDir}");
            return destDir;
        }

        if (Directory.Exists(destDir))
        {
            Directory.Delete(destDir, recursive: true);
        }
        Directory.CreateDirectory(destDir);

        var url = $"https://github.com/Lime-Loader/LimeLoader/releases/download/{version}/melon_data.zip";
        var zipPath = Path.Combine(Path.GetTempPath(), $"limeinteropbuilder-melon_data-{version}.zip");

        Console.WriteLine($"Downloading LimeLoader dependency bundle ({version})...");
        using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
        using (var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
        {
            response.EnsureSuccessStatusCode();
            await using var fileStream = File.Create(zipPath);
            await response.Content.CopyToAsync(fileStream);
        }

        try
        {
            Console.WriteLine("Extracting dependencies...");
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in archive.Entries)
                {
                    var relative = MapEntry(entry.FullName);
                    if (relative is null)
                    {
                        continue;
                    }

                    var destPath = Path.Combine(destDir, relative.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
                    entry.ExtractToFile(destPath, overwrite: true);
                }
            }
        }
        finally
        {
            File.Delete(zipPath);
        }

        await File.WriteAllTextAsync(markerFile, version);
        Console.WriteLine($"Dependencies ready at {destDir}");
        return destDir;
    }

    /// <summary>
    /// Maps a zip entry to its destination-relative path, or null to skip it.
    /// We only need the two managed dependency sets, not the embedded dotnet
    /// runtime or the native capstone binaries (neither Cpp2IL's dummy-dll output
    /// nor Il2CppInterop's xref scanning touch native disassembly for our use case).
    /// </summary>
    private static string? MapEntry(string entryFullName)
    {
        if (entryFullName.StartsWith(Cpp2IlPrefix, StringComparison.Ordinal))
        {
            var rest = entryFullName[Cpp2IlPrefix.Length..];
            if (rest.Length == 0 || rest.StartsWith("runtimes/", StringComparison.Ordinal))
            {
                return null;
            }
            return "Dependencies/Il2CppAssemblyGenerator/" + rest;
        }

        if (entryFullName.StartsWith(Net8Prefix, StringComparison.Ordinal))
        {
            var rest = entryFullName[Net8Prefix.Length..];
            if (rest.Length == 0 || rest.StartsWith("runtimes/", StringComparison.Ordinal))
            {
                return null;
            }
            return "net8/" + rest;
        }

        return null;
    }
}
