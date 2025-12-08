using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;

namespace PyCharmConnector;

public class ConnectorApplication : IExternalApplication
{
    public static DebugMonitor DebugMonitor;
    public static ExecuteMonitor ExecuteMonitor;

    public Result OnStartup(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized += OnApplicationInitialized;

        DebugMonitor = new(9001);
        ExecuteMonitor = new(5000);
        if (app.IsLateAddinLoading)
        {
            DebugMonitor.Start();
            ExecuteMonitor.Start();
            AssemblyFileMonitor.Start();
        }

        ExecuteEventHandler.ExecuteExternalEvent = ExternalEvent.Create(new ExecuteEventHandler());
        SuspendEventHandler.SuspendExternalEvent = ExternalEvent.Create(new SuspendEventHandler());

        Paths.Setup();
        Python.Setup();

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized -= OnApplicationInitialized;

        DebugMonitor?.Dispose();
        ExecuteMonitor?.Dispose();
        PythonFileMonitor.Stop();
        AssemblyFileMonitor.Stop();

        ExecuteEventHandler.ExecuteExternalEvent.Dispose();
        SuspendEventHandler.SuspendExternalEvent.Dispose();

        Python.Dispose();

        return Result.Succeeded;
    }

    private static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        DebugMonitor.Start();
        ExecuteMonitor.Start();
    }
}
