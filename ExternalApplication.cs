using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using System;
using System.IO;
using System.Reflection;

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

#if NET8_0_OR_GREATER
    private static PluginLoadContext? _isolatedContext;
    private static Type? _isolatedHostType;
#else
    private static bool _assemblyResolverRegistered;
#endif

    public Result OnStartup(UIControlledApplication app)
    {
        try
        {
#if !NET8_0_OR_GREATER
            RegisterNet48AssemblyResolver();
#endif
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

    public static void SetSafeguardEnabled(bool enabled)
    {
        _isSafeguardOn = enabled;
        UpdateButtonState();
    }

    public static void ToggleSafeguard()
    {
        _isSafeguardOn = !_isSafeguardOn;
        UpdateButtonState();
        NotifyIsolatedSafeguardToggled();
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
            ShutdownRuntimeHost();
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

            InitializeRuntimeHost(uiapp);
        }
        catch (Exception ex)
        {
            var rootEx = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
            Logger.Error("Failed to initialize Revit Python Server.", rootEx);
            TaskDialog.Show(
                "Revit Python Server",
                $"Failed to initialize Revit Python Server.{Environment.NewLine}{Environment.NewLine}{rootEx.Message}{Environment.NewLine}{Environment.NewLine}See log file for details:{Environment.NewLine}{Logger.LogFilePath}");
        }
    }

    private static void InitializeRuntimeHost(UIApplication uiapp)
    {
        Func<bool> checker = IsSafeguardEnabled;
        Action<bool> applyDefault = SetSafeguardEnabled;

#if NET8_0_OR_GREATER
        var assemblyPath = typeof(ExternalApplication).Assembly.Location;
        var pluginDir = Path.GetDirectoryName(assemblyPath)
                        ?? throw new InvalidOperationException("Could not determine RevitPythonServer plugin directory.");

        _isolatedContext ??= new PluginLoadContext(pluginDir);
        var isolatedAssembly = _isolatedContext.LoadFromAssemblyPath(assemblyPath);
        _isolatedHostType = isolatedAssembly.GetType("RevitPythonServer.RuntimeHost", throwOnError: true);

        var initMethod = _isolatedHostType!.GetMethod(
            "Initialize",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMethodException("RevitPythonServer.RuntimeHost", "Initialize");

        initMethod.Invoke(null, new object[] { uiapp, checker, applyDefault });
#else
        RuntimeHost.Initialize(uiapp, checker, applyDefault);
#endif
    }

    private static void NotifyIsolatedSafeguardToggled()
    {
        try
        {
#if NET8_0_OR_GREATER
            var notifyMethod = _isolatedHostType?.GetMethod(
                "NotifySafeguardToggled",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            notifyMethod?.Invoke(null, null);
#else
            RuntimeHost.NotifySafeguardToggled();
#endif
        }
        catch
        {
        }
    }

    private static void ShutdownRuntimeHost()
    {
#if NET8_0_OR_GREATER
        var shutdownMethod = _isolatedHostType?.GetMethod(
            "Shutdown",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        shutdownMethod?.Invoke(null, null);
        _isolatedHostType = null;
#else
        RuntimeHost.Shutdown();
#endif
    }

#if !NET8_0_OR_GREATER
    private static void RegisterNet48AssemblyResolver()
    {
        if (_assemblyResolverRegistered)
        {
            return;
        }

        _assemblyResolverRegistered = true;
        var pluginDir = Path.GetDirectoryName(typeof(ExternalApplication).Assembly.Location);
        if (string.IsNullOrEmpty(pluginDir))
        {
            return;
        }

        AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
        {
            try
            {
                var simpleName = new AssemblyName(args.Name).Name;
                if (string.IsNullOrEmpty(simpleName))
                {
                    return null;
                }

                var candidate = Path.Combine(pluginDir, simpleName + ".dll");
                if (File.Exists(candidate))
                {
                    return Assembly.LoadFrom(candidate);
                }
            }
            catch
            {
            }

            return null;
        };
    }
#endif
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
