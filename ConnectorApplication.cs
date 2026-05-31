using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Python.Runtime;
using System;
using System.IO;
using System.Text.RegularExpressions;

namespace PyCharmConnector;

public class ConnectorApplication : IExternalApplication
{
    public Result OnStartup(UIControlledApplication app)
    {
        try
        {
            app.Idling += App_Idling;
            app.SelectionChanged += App_SelectionChanged;
            app.ViewActivated += App_ViewActivated;
            app.ControlledApplication.ApplicationInitialized += App_ApplicationInitialized;
            return Result.Succeeded;
        }
        catch
        { 
        }
        return Result.Failed;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        try
        {
            app.Idling -= App_Idling;
            app.SelectionChanged -= App_SelectionChanged;
            app.ViewActivated -= App_ViewActivated;
            app.ControlledApplication.ApplicationInitialized -= App_ApplicationInitialized;
            Python.Dispose();
        }
        catch
        {
        }
        return Result.Succeeded;
    }

    private static void App_ApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        var _ = 0;
    }

    public static void App_Idling(object sender, IdlingEventArgs e)
    {
        try
        {
            var uiapp = new UIApplication(sender as Application);

            var folder = Path.GetDirectoryName(typeof(ConnectorApplication).Assembly.Location) ?? AppDomain.CurrentDomain.BaseDirectory;
            var path = Path.Combine(folder, "pythonconnector.json");
            var text = File.ReadAllText(path);
            var host = ParseString(text, "host");
            var port = ParsePort(text, "port");
            var pythonPath = ParseString(text, "pythonPath");

            Python.Setup(new FileInfo(pythonPath));

            using (Py.GIL())
            {
                Python.SetupUIApp(uiapp);

                // While developing:
                dynamic sys = Py.Import("sys");
                sys.path.append("C:\\Users\\hoyer\\source\\repos\\fireschnupfen\\PythonBridgeProject");

                dynamic remote_execution_bridge = Py.Import("remote_execution_bridge");
                remote_execution_bridge.initialize_bridge_event();
                remote_execution_bridge.start_background_server(host, port);
            }
        }
        catch
        {
            TaskDialog.Show("Error", "Failed to initialize Python Connector. Please check the configuration file and ensure that Python is properly set up.");
        }
    }

    private static void App_ViewActivated(object sender, ViewActivatedEventArgs e)
    {   
        Python.SetupView(e.CurrentActiveView);
    }

    private static void App_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        Python.SetupSelection(e.GetDocument(), e.GetSelectedElements());
    }

    private static int? ParsePort(string json, string key)
    {
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                var pattern = $"\"{Regex.Escape(key)}\"\\s*:\\s*(\\d+)";
                var m = Regex.Match(json, pattern, RegexOptions.IgnoreCase);
                if (m.Success && int.TryParse(m.Groups[1].Value, out var port))
                    if (port >= 1 && port <= 65535)
                        return port;
            }
            catch
            {
            }
        }

        return null;
    }

    private static string? ParseString(string json, string key)
    {
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                var pattern = $"\"{Regex.Escape(key)}\"\\s*:\\s*\"([^\"]*)\"";
                var m = Regex.Match(json, pattern, RegexOptions.IgnoreCase);
                if (m.Success)
                    return m.Groups[1].Value;
            }
            catch
            {
            }
        }

        return null;
    }
}
