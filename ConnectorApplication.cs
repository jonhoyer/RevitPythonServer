using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using System.Linq;
using System.Net.NetworkInformation;

namespace PyCharmConnector;

public class ConnectorApplication : IExternalApplication
{
    public Result OnStartup(UIControlledApplication app)
    {
        Settings.Load();

        DebugEventHandler.PortNumber = Settings.DebugPort;
        ExecuteEventHandler.PortNumber = Settings.ExecutePort;

        if (IPGlobalProperties.GetIPGlobalProperties() is { } props
            && !props.GetActiveTcpListeners().Any(x => x.Port == ExecuteEventHandler.PortNumber)
            && !props.GetActiveTcpConnections().Any(x => x.LocalEndPoint.Port == DebugEventHandler.PortNumber))
        {

            if (app.IsLateAddinLoading)
            {
                Paths.Start();
                DebugEventHandler.Start();
                ExecuteEventHandler.Start();
                // AssemblyFileMonitor.Start();
            }
            else
            {
                app.ControlledApplication.ApplicationInitialized += OnApplicationInitialized;
            }

            DebugEventHandler.DebugExternalEvent = ExternalEvent.Create(new DebugEventHandler());
            ExecuteEventHandler.ExecuteExternalEvent = ExternalEvent.Create(new ExecuteEventHandler());
            SuspendEventHandler.SuspendExternalEvent = ExternalEvent.Create(new SuspendEventHandler());

            Paths.Setup();
            Python.Setup();

            // AssemblyFileMonitor.DirectoryPath = Settings.AssemblyPath;
        }
        else
        {
            TaskDialog.Show("PyCharm Connector",
                "The PyCharm Connector wasn't loaded because a port conflict was detected. Please ensure that the configured ports for debugging and execution are not in use by other applications or Revit instance.",
                TaskDialogCommonButtons.Ok);
            return Result.Failed;
        }

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized -= OnApplicationInitialized;

        Paths.Stop();
        DebugEventHandler.Stop();
        ExecuteEventHandler.Stop();
        PythonFileMonitor.Stop();
        AssemblyFileMonitor.Stop();

        DebugEventHandler.DebugExternalEvent.Dispose();
        ExecuteEventHandler.ExecuteExternalEvent.Dispose();
        SuspendEventHandler.SuspendExternalEvent.Dispose();

        try
        {
            Python.Dispose();
        }
        catch
        {
            // Ignore errors on shutdown
        }

        return Result.Succeeded;
    }

    private static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        Paths.Start();
        DebugEventHandler.Start();
        ExecuteEventHandler.Start();
        // AssemblyFileMonitor.Start();
    }
}
