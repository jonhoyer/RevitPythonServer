using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.IO;

namespace RevitPythonServer;

public class ExternalApplication : IExternalApplication
{
    private const string SafeguardLongDescription =
        "When Safeguard is ON (default), every incoming Revit RPC execution runs inside an outer TransactionGroup " +
        "that is automatically rolled back before returning results—allowing scripts and AI coding agents to safely " +
        "query or prototype edits without modifying your open model.\n\n" +
        "Toggle Safeguard OFF when you want committed Transactions to persist in the active document as a single Undo step. " +
        "Unhandled script errors, invalid non-JSON results, or unclosed Transactions are still rolled back automatically.";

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
                typeof(ToggleSafeguardCommand).FullName)
            {
                ToolTip = GetSafeguardToolTip(isSafeguardOn: true),
                LongDescription = SafeguardLongDescription
            };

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
            Logger.Error("Failed to register Revit Python Server event handlers during startup.", ex);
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

    private static string GetSafeguardToolTip(bool isSafeguardOn)
    {
        return isSafeguardOn
            ? "Transaction Safeguard is ON: model edits are automatically rolled back after each RPC call. Click to toggle OFF and persist committed Transactions."
            : "Transaction Safeguard is OFF: committed Transactions from RPC calls persist in the open model as an Undo step. Click to toggle ON for rollback protection.";
    }

    private static void UpdateButtonState()
    {
        if (_safeguardButton == null) return;

        _safeguardButton.ItemText = _isSafeguardOn ? "Safeguard: ON" : "Safeguard: OFF";
        _safeguardButton.ToolTip = GetSafeguardToolTip(_isSafeguardOn);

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

            if (Python.IsInitialized)
            {
                try
                {
                    using (Py.GIL())
                    {
                        dynamic serverModule = Py.Import("revit_rpc.server");
                        serverModule._cleanup_server();
                    }
                }
                catch (Exception cleanupEx)
                {
                    Logger.Warning("Non-fatal error stopping revit_rpc background server during shutdown.", cleanupEx);
                }
            }

            Python.Dispose();
        }
        catch (Exception ex)
        {
            Logger.Error("Error during Revit Python Server shutdown.", ex);
        }
        return Result.Succeeded;
    }

    private static void App_ApplicationInitialized(object? sender, ApplicationInitializedEventArgs e)
    {
        try
        {
            var uiapp = sender as UIApplication
                        ?? (sender is Application rvtApp ? new UIApplication(rvtApp) : null)
                        ?? throw new InvalidOperationException("Could not obtain Revit UIApplication instance during startup.");

            var resolvedPython = PythonPathResolver.Resolve();
            Logger.Info($"Starting Revit Python Server using Python at '{resolvedPython.PythonHome}' ({resolvedPython.PythonDll}).");
            Python.Setup(resolvedPython);

            bool started;
            using (Py.GIL())
            {
                dynamic revit_rpc = Py.Import("revit_rpc");
                Func<bool> safeguardChecker = IsSafeguardEnabled;
                started = (bool)revit_rpc.start_background_server(uiapp, safeguard_checker: safeguardChecker);
            }

            if (!started)
            {
                Logger.Error($"Revit Python Server failed to bind background RPC listener on candidate ports. Log file: '{Logger.LogFilePath}'.");
                TaskDialog.Show(
                    "Revit Python Server",
                    $"Revit Python Server could not start the background RPC listener (candidate ports 9001–9010 may already be in use).{Environment.NewLine}{Environment.NewLine}See log file for details:{Environment.NewLine}{Logger.LogFilePath}");
            }
        }
        catch (Exception ex)
        {
            Logger.Error("Failed to initialize Revit Python Server.", ex);
            TaskDialog.Show(
                "Revit Python Server",
                $"Failed to initialize Revit Python Server.{Environment.NewLine}{Environment.NewLine}{ex.Message}{Environment.NewLine}{Environment.NewLine}See log file for details:{Environment.NewLine}{Logger.LogFilePath}");
        }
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
