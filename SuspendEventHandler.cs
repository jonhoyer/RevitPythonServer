using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.Threading;

namespace PyCharmConnector;

public class SuspendEventHandler : IExternalEventHandler
{
    private static Thread _pollThread;
    private static CancellationTokenSource _pollCancellation;
    private static int PollIntervalMs = 100;
    public static ExternalEvent SuspendExternalEvent;

    public void Execute(UIApplication app)
    {
        // Delegate actual work into the Python instance so we keep handler tiny.
        try
        {
            if (AssemblyFileMonitor.NewFiles is { Count: > 0 })
            {
                AssemblyFileMonitor.UpdateAssemblies();

                PythonEngine.ShutdownLight();
                PythonEngine.InitializeLight();
            }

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

    public string GetName()
    {
        return "PollEventHandler";
    }

    public static void StartPollThread()
    {
        if (_pollThread != null && _pollThread.IsAlive)
            return;

        _pollCancellation = new CancellationTokenSource();
        var token = _pollCancellation.Token;

        _pollThread = new Thread(() =>
        {
            while (!token.IsCancellationRequested)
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
            Name = "PyCharmConnector.PollThread"
        };

        _pollThread.Start();
    }

    public static void StopPollThread()
    {
        try
        {
            _pollCancellation?.Cancel();

            if (_pollThread != null && _pollThread.IsAlive)
            {
                // Give the thread a brief moment to finish cleanly
                if (!_pollThread.Join(500))
                {
                    try { _pollThread.Interrupt(); } catch { }
                }
            }
        }
        catch
        {
            // ignore stop errors
        }
        finally
        {
            _pollThread = null;
            _pollCancellation?.Dispose();
            _pollCancellation = null;
        }
    }
}