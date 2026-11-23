using System;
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
        @"^python3\d{1,2}\.dll$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static PythonEnvironment Resolve()
    {
        var assemblyFolder = Path.GetDirectoryName(typeof(PythonPathResolver).Assembly.Location)
            ?? AppDomain.CurrentDomain.BaseDirectory;

        var pythonHome = Path.Combine(assemblyFolder, "python");
        if (!Directory.Exists(pythonHome))
        {
            throw new InvalidOperationException(
                $"Bundled Python directory was not found at '{pythonHome}'.");
        }

        var pythonDll = Directory
            .EnumerateFiles(pythonHome)
            .FirstOrDefault(file => PythonDllPattern.IsMatch(Path.GetFileName(file)))
            ?? throw new InvalidOperationException(
                $"No python3XX.dll found in bundled Python directory '{pythonHome}'.");

        return new PythonEnvironment(pythonDll, pythonHome);
    }
}
