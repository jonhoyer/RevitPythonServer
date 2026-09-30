using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Python.Runtime;
using System;
using System.IO;
using System.Text.RegularExpressions;

namespace RevitPythonServer;

public class ExternalApplication : IExternalApplication
{
    private static PushButton? _safeguardButton;
    private static bool _isSafeguardOn = true;

    public Result OnStartup(UIControlledApplication app)
    {
        try
        {
            var panel = app.CreateRibbonPanel("Revit RPC");
            var assemblyPath = typeof(ExternalApplication).Assembly.Location;
            var btnData = new PushButtonData(
                "ToggleSafeguard", 
                "Safeguard: ON", 
                assemblyPath, 
                typeof(ToggleSafeguardCommand).FullName);
            
            if (panel.AddItem(btnData) is PushButton btn)
            {
                _safeguardButton = btn;
                UpdateButtonState();
            }

            app.ControlledApplication.ApplicationInitialized += App_ApplicationInitialized;
            return Result.Succeeded;
        }
        catch (Exception ex)
        {
            Logger.Error("Failed to register event handlers during startup.", ex);
        }
        return Result.Failed;
    }

    public static bool IsSafeguardEnabled()
    {
        return _isSafeguardOn;
    }

    public static void ToggleSafeguard()
    {
        _isSafeguardOn = !_isSafeguardOn;
        UpdateButtonState();
    }

    private static void UpdateButtonState()
    {
        if (_safeguardButton == null) return;
        
        _safeguardButton.ItemText = _isSafeguardOn ? "Safeguard: ON" : "Safeguard: OFF";
        
        try
        {
            var assemblyPath = typeof(ExternalApplication).Assembly.Location;
            var folder = Path.GetDirectoryName(assemblyPath) ?? AppDomain.CurrentDomain.BaseDirectory;
            var iconName = _isSafeguardOn ? "locked.png" : "unlocked.png";
            var iconPath = Path.Combine(folder, "icons", iconName);
            
            if (File.Exists(iconPath))
            {
                var uri = new Uri(iconPath, UriKind.Absolute);
                _safeguardButton.LargeImage = new System.Windows.Media.Imaging.BitmapImage(uri);
            }
        }
        catch (Exception ex)
        {
            Logger.Warning("Could not load safeguard button image.", ex);
        }
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        try
        {
            app.ControlledApplication.ApplicationInitialized -= App_ApplicationInitialized;
            Python.Dispose();
        }
        catch (Exception ex)
        {
            Logger.Error("Error during shutdown.", ex);
        }
        return Result.Succeeded;
    }

    private static void App_ApplicationInitialized(object? sender, ApplicationInitializedEventArgs e)
    {
        try
        {
            var uiapp = new UIApplication(sender as Application);

            string? host;
            int? port;

            try
            {
                var folder = Path.GetDirectoryName(typeof(ExternalApplication).Assembly.Location) ?? AppDomain.CurrentDomain.BaseDirectory;
                var path = Path.Combine(folder, "pythonserver.json");
                var text = File.ReadAllText(path);
                var pythonPath = ParseString(text, "pythonPath");
                if (string.IsNullOrWhiteSpace(pythonPath))
                    throw new InvalidOperationException("pythonPath is missing or empty in pythonserver.json.");

                host = ParseString(text, "host");
                port = ParsePort(text, "port");

                var resolvedPythonPath = PythonPathResolver.Resolve(pythonPath);
                Logger.Info($"Starting RevitPythonServer using Python from: {resolvedPythonPath}");
                Python.Setup(resolvedPythonPath);
            }
            catch (Exception ex)
            {
                Logger.Error("Failed to load or parse pythonserver.json.", ex);
                TaskDialog.Show("Error", "The pythonserver.json file is missing or invalid.");
                return;
            }

            using (Py.GIL())
            {
                dynamic revit_rpc = Py.Import("revit_rpc");
                Func<bool> safeguardChecker = IsSafeguardEnabled;
                revit_rpc.start_background_server(uiapp, host: host, port: port, safeguard_checker: safeguardChecker);
            }
        }
        catch (Exception ex)
        {
            Logger.Error("Failed to initialize Python Connector.", ex);
            TaskDialog.Show("Error", "Failed to initialize Python Connector. Please check the configuration file and ensure that Python is properly set up.");
            return;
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

[Autodesk.Revit.Attributes.Transaction(Autodesk.Revit.Attributes.TransactionMode.Manual)]
public class ToggleSafeguardCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, Autodesk.Revit.DB.ElementSet elements)
    {
        ExternalApplication.ToggleSafeguard();
        return Result.Succeeded;
    }
}

