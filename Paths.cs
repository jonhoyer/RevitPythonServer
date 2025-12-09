using System;
using System.Diagnostics;
using System.IO;

namespace PyCharmConnector;

public static class Paths
{
    public const string PythonVersion = "python313";

    public static string BaseFolder { get; private set; }

    public static string PathToPython { get; private set; }
    public static string PathToLib { get; private set; }
    public static string PathToScripts { get; private set; }

    public static string PathToPyCharm { get; private set; }
    public static string PathToPydevd { get; private set; }
    public static string PathToHelpers { get; private set; }

    public static void Setup()
    {
        // Prefer the assembly location; fall back to AppDomain base directory
        var asmLocation = Path.GetDirectoryName(typeof(Paths).Assembly.Location);
        BaseFolder = !string.IsNullOrEmpty(asmLocation)
            ? asmLocation
            : AppDomain.CurrentDomain.BaseDirectory;

        // Example layout: installer places files next to the add-in
        PathToPython = Path.Combine(BaseFolder, "Python"); // the embeddable interpreter folder
        PathToLib = Path.Combine(PathToPython, "Lib", "site-packages");
        PathToScripts = Path.Combine(BaseFolder, "Scripts"); // communication helper scripts
    }

    public static void SetupPathToPyCharm(Process process)
    {
        PathToPyCharm = PathToPydevd = PathToHelpers = string.Empty;

        try
        {
            if (process?.MainModule?.FileName is { } exePath
                && Path.GetDirectoryName(exePath) is { } directory
                && Directory.GetParent(directory)?.FullName is { } pathToPycharm)
            {
                PathToPyCharm = pathToPycharm;
                PathToPydevd = Path.Combine(pathToPycharm, "debug-eggs", "pydevd-pycharm");
                PathToHelpers = Path.Combine(pathToPycharm, "plugins", "python-ce", "helpers", "pycharm");
            }
        }
        catch
        {
        }
    }
}