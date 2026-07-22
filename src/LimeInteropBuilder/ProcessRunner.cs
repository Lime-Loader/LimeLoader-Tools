using System.Diagnostics;

namespace LimeInteropBuilder;

public static class ProcessRunner
{
    /// <summary>
    /// Path to the dotnet muxer currently hosting this process, so worker processes are
    /// launched with the same runtime the user already has on PATH - works identically
    /// on Windows/Linux/macOS since we never shell out to a platform-specific binary.
    /// </summary>
    private static readonly string DotnetHostPath = ResolveDotnetHost();

    private static string ResolveDotnetHost()
    {
        var mainModule = Process.GetCurrentProcess().MainModule?.FileName;
        if (!string.IsNullOrEmpty(mainModule) &&
            string.Equals(Path.GetFileNameWithoutExtension(mainModule), "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            return mainModule;
        }

        return "dotnet";
    }

    public static async Task<int> RunWorkerAsync(string workerDllPath, IEnumerable<string> args)
    {
        var psi = new ProcessStartInfo(DotnetHostPath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.ArgumentList.Add(workerDllPath);
        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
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
