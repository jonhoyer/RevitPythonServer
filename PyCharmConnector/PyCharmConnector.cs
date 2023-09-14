using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Windows;
using Engine;
using IronPython.Runtime;
using PortUtils;
using PyCharmConnector.Commands;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Policy;

namespace PyCharmConnector;

public class PyCharmConnector : IExternalApplication
{
    static PortMonitor Monitor = new PortMonitor(9001);

    static bool Suspended;

    public static UIControlledApplication UIControlledApplication;
    public static ControlledApplication ControlledApplication;
    public static UIApplication UIApplication;

    public static AppDomain Domain;
    // public static EngineProxy Engine;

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

        var info = new AppDomainSetup();
        info.ApplicationBase = @$"{user}\OneDrive\repos\RevitAPI\.cert\bin\";
        Domain = AppDomain.CreateDomain("EngineDomain", AppDomain.CurrentDomain.Evidence, info);
        
        // Engine = new EngineProxy(Domain);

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

    public static void OnSuspendCommand()
    {
        if (!Suspended)
        {
            Suspended = true;
            IronPythonEngine.Suspend();
            IronPythonEngine.PostCommand(SuspendCommand.CommandId);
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
    }

    public static void OnPortDisconnected(object sender, EventArgs _)
    {
        // AppDomain.Unload(Domain);
    }

    public static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        UIApplication = new UIApplication(sender as Application);

        Monitor.StartMonitoring();
    }

    public static void OnUIElementActivated(object sender, UIElementActivatedEventArgs e)
    {
        var cmdId = e.Item?.Id;
        // Debug.WriteLine(cmdId);
    }
}
