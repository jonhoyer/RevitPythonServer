using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;

namespace PyCharmConnector;

public class ConnectorApplication : IExternalApplication
{
    public Result OnStartup(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized += OnApplicationInitialized;

        Settings.Load();

        DebugEventHandler.PortNumber = Settings.DebugPort;
        ExecuteEventHandler.PortNumber = Settings.ExecutePort;

        if (app.IsLateAddinLoading)
        {
            DebugEventHandler.Start();
            ExecuteEventHandler.Start();
            AssemblyFileMonitor.Start();
        }

        DebugEventHandler.DebugExternalEvent = ExternalEvent.Create(new DebugEventHandler());
        ExecuteEventHandler.ExecuteExternalEvent = ExternalEvent.Create(new ExecuteEventHandler());
        SuspendEventHandler.SuspendExternalEvent = ExternalEvent.Create(new SuspendEventHandler());

        Paths.Setup();
        Python.Setup();

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized -= OnApplicationInitialized;

        DebugEventHandler.Stop();
        ExecuteEventHandler.Stop();
        PythonFileMonitor.Stop();
        AssemblyFileMonitor.Stop();

        DebugEventHandler.DebugExternalEvent.Dispose();
        ExecuteEventHandler.ExecuteExternalEvent.Dispose();
        SuspendEventHandler.SuspendExternalEvent.Dispose();

        Python.Dispose();

        return Result.Succeeded;
    }

    private static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        DebugEventHandler.Start();
        ExecuteEventHandler.Start();
        AssemblyFileMonitor.Start();
    }
}
