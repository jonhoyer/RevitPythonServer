using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using PyCharmConnector.ExternalEventHandler;

namespace PyCharmConnector;

public class ConnectorApplication : IExternalApplication
{
    private static ServerMonitor ServerMonitor;
    private static ServerLoop ServerLoop;
    private static TempPyFileMonitor PyFileMonitor;
    private static PythonFileChangeMonitor FileChangedMonitor;

    internal static Python Python;

    public Result OnStartup(UIControlledApplication app)
    {
        ConnectorApplication.ServerMonitor = new(9001);
        ConnectorApplication.ServerLoop = new(5000);
        ConnectorApplication.PyFileMonitor = new();
        ConnectorApplication.FileChangedMonitor = new(Python.PathToProject);

        if (app.IsLateAddinLoading)
        {
            ServerMonitor.Start();
            ServerLoop.Start();
            FileChangedMonitor.Start();

            DllFileChangeMonitor.Start();
        }

        app.ControlledApplication.ApplicationInitialized += OnApplicationInitialized;

        Python = new(app.ControlledApplication.VersionNumber);
        Python.PortNumber = 9001;

        Python.ConnectExternalEvent = ExternalEvent.Create(new ConnectEventHandler());
        Python.TerminateExternalEvent = ExternalEvent.Create(new TerminateEventHandler());
        Python.RunScriptExternalEvent = ExternalEvent.Create(new RunEventHandler());

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized -= OnApplicationInitialized;
        
        Python.ConnectExternalEvent.Dispose();
        Python.TerminateExternalEvent.Dispose();
        Python.RunScriptExternalEvent.Dispose();
        
        ServerMonitor?.Dispose();
        ServerLoop?.Dispose();
        PyFileMonitor?.Dispose();
        FileChangedMonitor?.Dispose();

        DllFileChangeMonitor.Stop();

        return Result.Succeeded;
    }

    private static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        ServerMonitor.Start();
        ServerLoop.Start();
        FileChangedMonitor.Start();
    }
}
