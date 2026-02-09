using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.IO;
using System.Reflection;
using System.Threading;

namespace PyCharmConnector;

public class SuspendEventHandler : IExternalEventHandler
{
    private const int PollIntervalMs = 100;

    private static Thread _backgroundThread;
    private static volatile bool _stopRequested;
    public static ExternalEvent SuspendExternalEvent;

    public string GetName() => "SuspendEventHandler";

    public void Execute(UIApplication app)
    {

        // Delegate actual work into the Python instance so we keep handler tiny.
        try
        {
            // if (AssemblyFileMonitor.NewFiles is { Count: > 0 })
            // {
            //     AssemblyFileMonitor.UpdateAssemblies();
            // 
            //     PythonEngine.ShutdownLight();
            //     PythonEngine.InitializeLight();
            // }

            using (Py.GIL())
            {
                try
                {
                    Python.SetupVariables(app);
                    PythonEngine.Exec("pass", null, Py.Import("main").GetAttr("__dict__"));
                }
                catch (Exception)
                {
                }
            }
        }
        catch
        {
            // swallow - keep handler robust
        }
    }

    public static void StartPollThread()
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
                    SuspendExternalEvent?.Raise();
                }
                catch
                {
                    // swallow any exceptions thrown when raising the event
                }

                try
                {
                    Thread.Sleep(PollIntervalMs);
                }
                catch (ThreadInterruptedException)
                {
                    break;
                }
            }
        })
        {
            IsBackground = true,
            Name = "PyCharmConnector.SuspendThread"
        };

        _backgroundThread.Start();
    }

    public static void StopPollThread()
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