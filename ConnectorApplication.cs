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
            app.ControlledApplication.ApplicationInitialized += App_ApplicationInitialized;
            app.SelectionChanged += App_SelectionChanged;
            app.ViewActivated += App_ViewActivated;
            return Result.Succeeded;
        }
        catch (Exception ex)
        {
            Logger.Error("Failed to register event handlers during startup.", ex);
        }
        return Result.Failed;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        try
        {
            app.ControlledApplication.ApplicationInitialized -= App_ApplicationInitialized;
            app.SelectionChanged -= App_SelectionChanged;
            app.ViewActivated -= App_ViewActivated;
            Python.Dispose();
        }
        catch (Exception ex)
        {
            Logger.Error("Error during shutdown.", ex);
        }
        return Result.Succeeded;
    }

    private static void App_ApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        try
        {
            var uiapp = new UIApplication(sender as Application);

            string? host;
            int? port;

            try
            {
                var folder = Path.GetDirectoryName(typeof(ConnectorApplication).Assembly.Location) ?? AppDomain.CurrentDomain.BaseDirectory;
                var path = Path.Combine(folder, "pythonconnector.json");
                var text = File.ReadAllText(path);
                var pythonPath = ParseString(text, "pythonPath");

                host = ParseString(text, "host");
                port = ParsePort(text, "port");

                Python.Setup(new FileInfo(pythonPath));
            }
            catch (Exception ex)
            {
                Logger.Error("Failed to load or parse pythonconnector.json.", ex);
                TaskDialog.Show("Error", "The pythonconnector.json file is missing or invalid.");
                return;
            }

            using (Py.GIL())
            {
                try
                {
                    // While developing:
                    dynamic sys = Py.Import("sys");
                    sys.path.append("C:\\Users\\hoyer\\source\\repos\\fireschnupfen\\revit-rpc");
                    // While developing

                    Python.SetupUIApp(uiapp);
                }
                catch (Exception ex)
                {
                    Logger.Error("Failed to set up revit-rpc in the Python environment.", ex);
                    TaskDialog.Show("Error", "The revit-rpc package is not installed in the spcified python enviroment");
                    return;
                }

                dynamic revit_rpc = Py.Import("revit_rpc.server");
                revit_rpc.initialize_bridge_event();
                revit_rpc.start_background_server(host: host, port: port);
            }
        }
        catch (Exception ex)
        {
            Logger.Error("Failed to initialize Python Connector.", ex);
            TaskDialog.Show("Error", "Failed to initialize Python Connector. Please check the configuration file and ensure that Python is properly set up.");
            return;
        }
    }

    private static void App_ViewActivated(object sender, ViewActivatedEventArgs e)
    {
        using (Py.GIL())
        {
            Python.SetupView(e.CurrentActiveView);
        }
    }

    private static void App_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        using (Py.GIL())
        {
            Python.SetupSelection(e.GetDocument(), e.GetSelectedElements());
        }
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
            catch (Exception ex)
            {
                Logger.Warning($"Failed to parse port for key '{key}'.", ex);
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
            catch (Exception ex)
            {
                Logger.Warning($"Failed to parse string for key '{key}'.", ex);
            }
        }

        return null;
    }
}
