using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using PyCharmConnector.ExternalEventHandler;

namespace PyCharmConnector;

public class ConnectorApplication : IExternalApplication
{
    private static readonly PortMonitor Monitor = new(5678);

    internal static Python Python;

    public Result OnStartup(UIControlledApplication app)
    {
        if (app.IsLateAddinLoading)
        {
            Monitor.StartThread();
        }

        app.ControlledApplication.ApplicationInitialized += OnApplicationInitialized;

        Python = new(app.ControlledApplication.VersionNumber);

        Python.ConnectExternalEvent = ExternalEvent.Create(new ConnectEventHandler());
        Python.TerminateExternalEvent = ExternalEvent.Create(new TerminateEventHandler());
        Python.SuspendExternalEvent = ExternalEvent.Create(new SuspendEventHandler());

        RibbonPanel ribbonPanel = app.CreateRibbonPanel("PyCharm Connector");

        // Register external command for suspending
        var suspendPbd = new PushButtonData(
            "SuspendPython",
            "Suspend Python",
            System.Reflection.Assembly.GetExecutingAssembly().Location,
            "PyCharmConnector.SuspendPythonCommand"
        );

        // Register external command for connecting
        var connectPbd = new PushButtonData(
            "ConnectPython",
            "Connect Python",
            System.Reflection.Assembly.GetExecutingAssembly().Location,
            "PyCharmConnector.ConnectPythonCommand"
        );

        // Register external command for connecting
        var executePbd = new PushButtonData(
            "ExecutePython",
            "Execute Python",
            System.Reflection.Assembly.GetExecutingAssembly().Location,
            "PyCharmConnector.ExecutePythonCommand"
        );

        // Set embedded image for the button
        var assembly = System.Reflection.Assembly.GetExecutingAssembly();
        using (var stream = assembly.GetManifestResourceStream("PyCharmConnector.Resources.pycharm-32.png"))
        {
            if (stream != null)
            {
                var bitmap = new System.Windows.Media.Imaging.PngBitmapDecoder(
                    stream,
                    System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                    System.Windows.Media.Imaging.BitmapCacheOption.OnLoad
                );
                suspendPbd.LargeImage = bitmap.Frames[0];
                connectPbd.LargeImage = bitmap.Frames[0];
                executePbd.LargeImage = bitmap.Frames[0];
            }
        }

        using (var stream = assembly.GetManifestResourceStream("PyCharmConnector.Resources.pycharm-16.png"))
        {
            if (stream != null)
            {
                var bitmap = new System.Windows.Media.Imaging.PngBitmapDecoder(
                    stream,
                    System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                    System.Windows.Media.Imaging.BitmapCacheOption.OnLoad
                );
                suspendPbd.Image = bitmap.Frames[0];
                connectPbd.Image = bitmap.Frames[0];
                executePbd.Image = bitmap.Frames[0];
            }
        }

        ribbonPanel.AddItem(suspendPbd);
        ribbonPanel.AddItem(connectPbd);
        ribbonPanel.AddItem(executePbd);

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized -= OnApplicationInitialized;
        
        Python.ConnectExternalEvent.Dispose();
        Python.TerminateExternalEvent.Dispose();
        Python.SuspendExternalEvent.Dispose();
        
        Monitor.Dispose();

        return Result.Succeeded;
    }

    private static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        Monitor.StartThread();
    }
}
