using System.Diagnostics;

namespace LimeInteropBuilder;

public static class ProcessRunner
{
    /// <summary>
    /// Filename of a worker's native apphost for the current OS - built for every
    /// worker project regardless of configuration, so this works for framework-dependent
    /// dev builds and self-contained release builds alike without needing a "dotnet"
    /// prefix or muxer resolution.
    /// </summary>
    public static string ExecutableName(string assemblyName) =>
        OperatingSystem.IsWindows() ? assemblyName + ".exe" : assemblyName;

    /// <summary>
    /// Directory of the .NET install currently hosting this process, if it was launched
    /// via a "dotnet" muxer. Self-contained worker builds ignore this entirely (they carry
    /// their own runtime), but a framework-dependent worker's apphost only searches
    /// well-known/global install locations by default - if dotnet lives somewhere
    /// non-standard (a local user install, a container, etc, as opposed to a location the
    /// apphost's hostfxr already knows about) it fails to resolve the runtime unless
    /// DOTNET_ROOT points at it explicitly, so we forward it to the child process.
    /// </summary>
    private static readonly string? DotnetRoot = ResolveDotnetRoot();

    private static string? ResolveDotnetRoot()
    {
        var mainModule = Process.GetCurrentProcess().MainModule?.FileName;
        if (!string.IsNullOrEmpty(mainModule) &&
            string.Equals(Path.GetFileNameWithoutExtension(mainModule), "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            return Path.GetDirectoryName(mainModule);
        }

        return null;
    }

    public static async Task<int> RunWorkerAsync(string workerExePath, IEnumerable<string> args)
    {
        var psi = new ProcessStartInfo(workerExePath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        if (DotnetRoot is not null)
        {
            psi.Environment["DOTNET_ROOT"] = DotnetRoot;
            psi.Environment["DOTNET_ROOT_X64"] = DotnetRoot;
        }

        using var process = new Process { StartInfo = psi };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) Console.WriteLine($"  {e.Data}"); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) Console.Error.WriteLine($"  {e.Data}"); };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync();

        return process.ExitCode;
    }
}
