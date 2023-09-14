using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Windows;
using Engine;
using PortUtils;
using PyCharmConnector.Commands;
using System;
using System.Diagnostics;

namespace PyCharmConnector;

public class PyCharmConnector : IExternalApplication
{
    static PortMonitor Monitor = new PortMonitor(9001);

    static bool Suspended;

    static UIControlledApplication UIControlledApplication;
    static ControlledApplication ControlledApplication;
    static UIApplication UIApplication;
    static IntPtr WindowHandle;

    public Result OnStartup(UIControlledApplication app)
    {
        UIControlledApplication = app;
        ControlledApplication = app.ControlledApplication;

        ComponentManager.UIElementActivated += OnUIElementActivated;
        ControlledApplication.ApplicationInitialized += OnApplicationInitialized;
        Monitor.PortConnected += OnPortConnected;
        Monitor.PortDisconnected += OnPortDisconnected;

        PanelBuilder.BuildRibbonPanel(app);

        var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        ComponentManager.UIElementActivated -= OnUIElementActivated;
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

    public static void WriteToConsole(string line)
    {
        Debug.WriteLine(line);
    }
    
    public static void OnSuspendCommand(IntPtr hWnd)
    {
        if (!Suspended)
        {
            Suspended = true;
            
            IronPythonEngine.PostCommand(SuspendCommand.CommandId);
            
            PassWindowControl(hWnd);
        }
    }

    public static void OnRunCommand()
    {
        if (Suspended)
        {
            Suspended = false;
        }
    }

    public static void OnPortConnected(object sender, EventArgs _)
    {
        IronPythonEngine.CreateEngine(UIControlledApplication, UIApplication);
        IronPythonEngine.PostCommand(ConnectCommand.CommandId);
        
        IronPythonEngine.Scope.SetVariable("debug", WriteToConsole);
        
        PassWindowControl(WindowHandle);
    }

    public static void OnPortDisconnected(object sender, EventArgs _)
    {
        IronPythonEngine.PostCommand(DisconnectCommand.CommandId);
        
        PassWindowControl(WindowHandle);
    }

    public static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        UIApplication = new UIApplication(sender as Application);
        WindowHandle = UIApplication.MainWindowHandle;
        Monitor.StartMonitoring();
    }

    public static void OnUIElementActivated(object sender, UIElementActivatedEventArgs e)
    {
        var cmdId = e.Item?.Id;
        // Debug.WriteLine(cmdId);
    }
}
