namespace LimeInteropBuilder;

public static class ProjectScaffolder
{
    /// <summary>
    /// Assembles the final generated dotnet project: copies the MelonLoader/Il2CppInterop
    /// runtime dependencies and the freshly generated interop assemblies into the output
    /// directory, then writes a .csproj and a starter mod class that reference them.
    /// </summary>
    public static void Scaffold(string outputDir, string projectName, string interopDllDir, string net8DepsDir)
    {
        Directory.CreateDirectory(outputDir);

        var dependenciesDir = Path.Combine(outputDir, "Dependencies");
        var interopDir = Path.Combine(outputDir, "Interop");
        Directory.CreateDirectory(dependenciesDir);
        Directory.CreateDirectory(interopDir);

        var dependencyDlls = CopyDlls(net8DepsDir, dependenciesDir, skip: ["MelonLoader.NativeHost.dll"]);
        var interopDlls = CopyDlls(interopDllDir, interopDir, skip: []);

        if (interopDlls.Count == 0)
        {
            throw new InvalidOperationException($"No interop assemblies were found in '{interopDllDir}'.");
        }

        var csprojPath = Path.Combine(outputDir, $"{projectName}.csproj");
        File.WriteAllText(csprojPath, Templates.BuildCsproj(projectName, dependencyDlls, interopDlls));

        var modPath = Path.Combine(outputDir, $"{projectName}Mod.cs");
        if (!File.Exists(modPath))
        {
            File.WriteAllText(modPath, Templates.BuildModCs(projectName));
        }
    }

    private static List<string> CopyDlls(string sourceDir, string destDir, IReadOnlyCollection<string> skip)
    {
        var names = new List<string>();
        foreach (var file in Directory.GetFiles(sourceDir, "*.dll", SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var fileName = Path.GetFileName(file);
            if (skip.Contains(fileName))
            {
                continue;
            }

            File.Copy(file, Path.Combine(destDir, fileName), overwrite: true);
            names.Add(fileName);
        }
        return names;
    }
}
