using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace RevitPythonServer;

public sealed class PythonEnvironment
{
    public PythonEnvironment(string pythonDll, string pythonHome)
    {
        PythonDll = pythonDll;
        PythonHome = pythonHome;
    }

    public string PythonDll { get; }

    public string PythonHome { get; }
}

public static class PythonPathResolver
{
    private static readonly Regex PythonDllPattern = new(
        @"^python\d{2,3}\.dll$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static PythonEnvironment Resolve()
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "python",
            Arguments = "-c \"import sys; print(sys.base_prefix)\"",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start 'python' process.");

        var output = process.StandardOutput.ReadToEnd().Trim();
        var error = process.StandardError.ReadToEnd().Trim();
        process.WaitForExit();

        if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(output) || !Directory.Exists(output))
        {
            throw new InvalidOperationException(
                $"Failed to resolve Python installation via 'python' (exit {process.ExitCode}): {error}");
        }

        var pythonDll = Directory
            .EnumerateFiles(output)
            .FirstOrDefault(file => PythonDllPattern.IsMatch(Path.GetFileName(file)))
            ?? throw new InvalidOperationException(
                $"No pythonNN.dll or pythonNNN.dll found in '{output}'.");

        return new PythonEnvironment(pythonDll, output);
    }
}
