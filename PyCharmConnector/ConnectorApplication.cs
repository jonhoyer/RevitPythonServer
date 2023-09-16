using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Windows;
using System;
using System.Diagnostics;

namespace PyCharmConnector;

public class ConnectorApplication : IExternalApplication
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
        Engine.Suspend();
        PassWindowControl(hWnd);
    }

    public static void OnPortConnected(object sender, EventArgs _)
    {
        Engine.CreateEngine(UIControlledApplication, UIApplication);
        Engine.Connect();
        
        PassWindowControl(WindowHandle);
    }

    public static void OnPortDisconnected(object sender, EventArgs _)
    {
        Engine.TerminateCommand();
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
