using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using PyCharmConnector.ExternalEventHandler;

namespace PyCharmConnector;

// ReSharper disable once ClassNeverInstantiated.Global
public class ConnectorApplication : IExternalApplication
{
    internal static ExternalEvent ConnectExternalEvent;
    internal static ExternalEvent TerminateExternalEvent;
    
    internal static ExternalEvent ItemExecutedExternalEvent;
    
    private static readonly PortMonitor Monitor = new(9001);
    internal static Python Python;

    public Result OnStartup(UIControlledApplication app)
    {
        if (app.IsLateAddinLoading) 
        { 
            Monitor.StartThread(); 
        }
        
        app.ControlledApplication.ApplicationInitialized += OnApplicationInitialized;

        Python = new(app.ControlledApplication.VersionNumber);

        ConnectExternalEvent = ExternalEvent.Create(new ConnectEventHandler());
        TerminateExternalEvent = ExternalEvent.Create(new TerminateEventHandler());
        Python.SuspendExternalEvent = ExternalEvent.Create(new SuspendEventHandler());
        
        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized -= OnApplicationInitialized;
        
        ConnectExternalEvent.Dispose();
        TerminateExternalEvent.Dispose();
        Python.SuspendExternalEvent.Dispose();
        
        Monitor.Dispose();
        // Python.Dispose();

        return Result.Succeeded;
    }

    private static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        Monitor.StartThread();
    }
}
