using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Windows;
using System;
using System.Diagnostics;
using System.Threading;
using Autodesk.Revit.DB;
using Python.Runtime;

namespace PyCharmConnector;

public class ConnectorApplication : IExternalApplication
{
    public static bool KeepThreadAlive = true;
    
    public static event EventHandler SuspendEvent;
    
    public static Thread SecondThread;
    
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
        
        Monitor.PortSuspended += OnPortSuspended;
        Monitor.PortConnected += OnPortConnected;
        Monitor.PortDisconnected += OnPortDisconnected;

        SecondThread = new Thread(ThreadMethod);
        SecondThread.Start();
        
        PanelBuilder.BuildRibbonPanel(app);

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        // ComponentManager.UIElementActivated -= OnUIElementActivated;
        
        ControlledApplication.ApplicationInitialized -= OnApplicationInitialized;
        
        Monitor.PortConnected -= OnPortSuspended;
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
    
    public static void PostCommand(RevitCommandId cmdId)
    {
        try
        {
            UIApplication.PostCommand(cmdId);
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
        }
    }
    
    public static void OnPortSuspended(object sender, PortMonitorEventArgs e)
    {
        // PostCommand(Commands.SuspendCommand.CommandId);
        // PassWindowControl(e.WindowHandle);
    }

    public static void OnPortConnected(object sender, PortMonitorEventArgs _)
    {
        // SecondThread = new Thread(ThreadMethod);
        // Python.InitializeEngine(UIApplication);
        PostCommand(Commands.ConnectCommand.CommandId);
        // Python.ConnectCommand(UIApplication);
        PassWindowControl(WindowHandle);
    }

    public static void ThreadMethod()
    {
        ConnectorApplication.SuspendEvent += EventHandler;

        while (KeepThreadAlive)
        {
            Thread.Sleep(1000);
        }
        
        ConnectorApplication.SuspendEvent -= EventHandler;
    }

    public static void InvokeSuspendEvent()
    {
        SuspendEvent?.Invoke(typeof(ConnectorApplication), EventArgs.Empty);
    }

    public static void EventHandler(object sender, EventArgs e)
    {
        TransactionMethod();
    }
    
    public static void TransactionMethod()
    {
        var doc = UIApplication.ActiveUIDocument.Document;

        using var trans = new Transaction(doc, "Transaction");
        {
            trans.Start();

            doc.Delete(new FilteredElementCollector(doc)
                .WhereElementIsNotElementType()
                .OfClass(typeof(Wall))
                .ToElementIds());

            trans.Commit();
        } 
    }
    
    public static void OnPortDisconnected(object sender, PortMonitorEventArgs _)
    {
        KeepThreadAlive = false;
        // PostCommand(Commands.DisconnectCommand.CommandId);
        // PassWindowControl(WindowHandle);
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
