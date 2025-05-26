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

        // Register external command for suspending
        RibbonPanel ribbonPanel = app.CreateRibbonPanel("PyCharm Connector");
        var pushButtonData = new PushButtonData(
            "SuspendPython",
            "Suspend Python",
            System.Reflection.Assembly.GetExecutingAssembly().Location,
            "PyCharmConnector.SuspendPythonCommand"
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
                pushButtonData.LargeImage = bitmap.Frames[0];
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
                pushButtonData.Image = bitmap.Frames[0];
            }
        }
        ribbonPanel.AddItem(pushButtonData);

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
