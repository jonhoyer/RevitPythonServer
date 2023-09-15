using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Windows;
using Engine;
using PortUtils;
using System;
using System.Diagnostics;

namespace PyCharmConnector;

public class PyCharmConnector : IExternalApplication
{
    static PortMonitor Monitor = new PortMonitor(9001);
    
    static UIControlledApplication UIControlledApplication;
    static ControlledApplication ControlledApplication;
    static UIApplication UIApplication;
    static IntPtr WindowHandle;

    public Result OnStartup(UIControlledApplication app)
    {
        UIControlledApplication = app;
        ControlledApplication = app.ControlledApplication;

        // ComponentManager.UIElementActivated += OnUIElementActivated;
        
        ControlledApplication.ApplicationInitialized += OnApplicationInitialized;
        Monitor.PortConnected += OnPortConnected;
        Monitor.PortDisconnected += OnPortDisconnected;

        PanelBuilder.BuildRibbonPanel(app);

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        // ComponentManager.UIElementActivated -= OnUIElementActivated;
        
        ControlledApplication.ApplicationInitialized -= OnApplicationInitialized;
        Monitor.PortConnected -= OnPortConnected;
        Monitor.PortDisconnected -= OnPortDisconnected;

        Monitor.StopMonitoring();

        return Result.Succeeded;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
        
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    public static extern void SetForegroundWindow(IntPtr hWnd);

    public static void PassWindowControl(IntPtr hWnd)
    {
        var currHWnd = GetForegroundWindow();
        SetForegroundWindow(hWnd);
        SetForegroundWindow(currHWnd);
    }
    
    public static void OnSuspendCommand(IntPtr hWnd)
    {
        IronPythonEngine.Suspend();
        PassWindowControl(hWnd);
    }

    public static void OnRunCommand()
    {
        IronPythonEngine.Continue();
    }

    public static void OnPortConnected(object sender, EventArgs _)
    {
        IronPythonEngine.CreateEngine(UIControlledApplication, UIApplication);
        IronPythonEngine.Connect();
        
        PassWindowControl(WindowHandle);
    }

    public static void OnPortDisconnected(object sender, EventArgs _)
    {
        IronPythonEngine.DisconnectMethod();
    }

    public static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        UIApplication = new UIApplication(sender as Application);
        WindowHandle = UIApplication.MainWindowHandle;
        Monitor.StartMonitoring();
    }

    public static void OnUIElementActivated(object sender, UIElementActivatedEventArgs e)
    {
        Debug.WriteLine(e.Item?.Id);
    }
}
