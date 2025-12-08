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
    public static string PathToPytest { get; private set; }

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
        try
        {
            var exePath = process?.MainModule?.FileName ?? string.Empty;
            var containingDir = !string.IsNullOrEmpty(exePath)
                ? Path.GetDirectoryName(exePath) ?? string.Empty
                : string.Empty;

            var parentDirInfo = !string.IsNullOrEmpty(containingDir)
                ? Directory.GetParent(containingDir)
                : null;

            var oneUpDir = parentDirInfo?.FullName ?? string.Empty;

            // Prefer the parent directory if available, otherwise use the containing directory.
            PathToPyCharm = !string.IsNullOrEmpty(oneUpDir) ? oneUpDir : containingDir;

            if (!string.IsNullOrEmpty(PathToPyCharm))
            {
                PathToPydevd = Path.Combine(PathToPyCharm, "debug-eggs", "pydevd-pycharm");
                PathToPytest = Path.Combine(PathToPyCharm, "plugins", "python-ce", "helpers", "pycharm");
            }
            else
            {
                PathToPydevd = string.Empty;
                PathToPytest = string.Empty;
            }
        }
        catch
        {
            PathToPyCharm = string.Empty;
            PathToPydevd = string.Empty;
            PathToPytest = string.Empty;
        }
    }

    public static void TeardownPathToPycharm()
    {
        PathToPyCharm = string.Empty;
        PathToPydevd = string.Empty;
    }
}