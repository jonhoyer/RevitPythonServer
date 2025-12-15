using Autodesk.Revit.UI;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace PyCharmConnector;

public static class Paths
{
    private const int PollIntervalMs = 100;
    private const string ProcessName = "pycharm64";
    public const string PythonVersion = "python313";

    private static Thread _backgroundThread;
    private static volatile bool _stopRequested;
    private static HashSet<string> _pycharmExePaths = new();

    public static string BaseFolder { get; private set; }

    public static string PathToPython { get; private set; }
    public static string PathToLib { get; private set; }
    public static string PathToScripts { get; private set; }

    public static string PathToPyCharm { get; private set; } =
        @"C:\Program Files\JetBrains\PyCharm 2024.3.6";
    public static string PathToPydevd { get; private set; } =
        @"C:\Program Files\JetBrains\PyCharm 2024.3.6\debug-eggs\pydevd-pycharm";
    public static string PathToHelpers { get; private set; } =
        @"C:\Program Files\JetBrains\PyCharm 2024.3.6\plugins\python-ce\helpers\pycharm";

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

    public static void Start()
    {
        // avoid creating duplicate background threads
        if (_backgroundThread != null && _backgroundThread.IsAlive)
            return;

        _stopRequested = false;
        _backgroundThread = new Thread(() =>
        {
            while (!_stopRequested)
            {
                try
                {
                    // check each process with the desired name
                    foreach (var process in Process.GetProcessesByName(ProcessName))
                    {
                        if (process?.MainModule?.FileName is { } exePath
                            && Path.GetDirectoryName(exePath) is { } directory
                            && Directory.GetParent(directory)?.FullName is { } pathToPycharm
                            && PathToPyCharm != pathToPycharm)
                        {
                            if (PathToPyCharm != string.Empty && PathToPyCharm != pathToPycharm)
                                    TaskDialog.Show("Multiple PyCharm Instances", 
                                        $"Running multiple different pycharm versions at once can cause problems when trying to debug and test code! Only one version should be run at once!");

                            PathToPyCharm = pathToPycharm;
                            PathToPydevd = Path.Combine(pathToPycharm, "debug-eggs", "pydevd-pycharm");
                            PathToHelpers = Path.Combine(pathToPycharm, "plugins", "python-ce", "helpers", "pycharm");
                        }
                    }
                }
                catch
                {
                    // resilient: ignore any transient failure and continue polling
                }

                Thread.Sleep(PollIntervalMs); // poll interval (1s). Adjust if needed.
            }
        })
        {
            IsBackground = true,
            Name = "PyCharmConnector.DebugThread"
        };

        _backgroundThread.Start();
    }

    public static void Stop()
    {
        _stopRequested = true;
        if (_backgroundThread != null && _backgroundThread.IsAlive)
        {
            // give the thread a short time to exit gracefully
            if (!_backgroundThread.Join(1000))
            {
                try
                {
                    _backgroundThread.Abort();
                }
                catch
                {
                    // best effort; swallow exceptions on dispose
                }
            }
        }
    }
}