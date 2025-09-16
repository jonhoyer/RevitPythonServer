using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using PyCharmConnector.ExternalEventHandler;
using System.Threading;

namespace PyCharmConnector;

public class ConnectorApplication : IExternalApplication
{
    private static readonly ServerMonitor ServerMonitor = new(9001);
    private static readonly ServerLoop ServerLoop = new(5000);
    private static readonly TempPyFileMonitor PyFileMonitor = new();

    internal static Python Python;

    public Result OnStartup(UIControlledApplication app)
    {
        if (app.IsLateAddinLoading)
        {
            ServerMonitor.Start();
            ServerLoop.Start();
        }

        app.ControlledApplication.ApplicationInitialized += OnApplicationInitialized;

        Python = new(app.ControlledApplication.VersionNumber);
        Python.PortNumber = 9001;

        Python.ConnectExternalEvent = ExternalEvent.Create(new ConnectEventHandler());
        Python.TerminateExternalEvent = ExternalEvent.Create(new TerminateEventHandler());
        Python.SuspendExternalEvent = ExternalEvent.Create(new SuspendEventHandler());
        Python.RunScriptExternalEvent = ExternalEvent.Create(new ExecPythonEventHandler());

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized -= OnApplicationInitialized;
        
        Python.ConnectExternalEvent.Dispose();
        Python.TerminateExternalEvent.Dispose();
        Python.SuspendExternalEvent.Dispose();
        
        ServerMonitor?.Dispose();
        ServerLoop?.Dispose();
        PyFileMonitor?.Dispose();

        return Result.Succeeded;
    }

    private static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        ServerMonitor.Start();
        ServerLoop.Start();
    }
}
