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

    public static string PathToPyCharm { get; private set; }

    public static string _pathToPydevd;
    public static string PathToPydevd 
    {
        get => @"C:\Program Files\JetBrains\PyCharm 2024.3.6\debug-eggs\pydevd-pycharm";
        private set => _pathToPydevd = value; 
    }
    public static string PathToHelpers { get; private set; }

    public static void Setup()
    {
        var asmLocation = Path.GetDirectoryName(typeof(Paths).Assembly.Location);
        BaseFolder = !string.IsNullOrEmpty(asmLocation)
            ? asmLocation
            : AppDomain.CurrentDomain.BaseDirectory;

        PathToPython = Path.Combine(BaseFolder, "Python");
        PathToLib = Path.Combine(PathToPython, "Lib", "site-packages");
        PathToScripts = Path.Combine(BaseFolder, "Scripts");
    }

    public static void Start()
    {
        if (_backgroundThread != null && _backgroundThread.IsAlive)
            return;

        _stopRequested = false;
        _backgroundThread = new Thread(() =>
        {
            while (!_stopRequested)
            {
                try
                {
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
                }

                Thread.Sleep(PollIntervalMs);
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
            if (!_backgroundThread.Join(1000))
            {
                try
                {
                    _backgroundThread.Abort();
                }
                catch
                {
                }
            }
        }
    }
}