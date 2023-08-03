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

public class Proxy : MarshalByRefObject
{
    public Assembly GetAssembly(string assemblyPath)
    {
        try
        {
            return Assembly.LoadFile(assemblyPath);
        }
        catch (Exception)
        {
            return null;
            // throw new InvalidOperationException(ex);
        }
    }
}

public class EngineProxy
{
    MethodInfo CreateEngineInfo;
    MethodInfo PostCommandInfo;
    MethodInfo SuspendInfo;
    MethodInfo ConnectInfo;
    MethodInfo DisconnectInfo;

    object Instance;

    public EngineProxy(AppDomain domain)
    {
        var type = typeof(Proxy);
        var proxy = (Proxy)domain.CreateInstanceAndUnwrap(
            type.Assembly.FullName,
            type.FullName);

        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string path = @$"{user}\OneDrive\repos\RevitAPI\.cert\bin\Collections.dll";

        // proxy.GetAssembly($@"C:\Program Files\Autodesk\Revit 2022\RevitAPI.dll");
        // proxy.GetAssembly($@"C:\Program Files\Autodesk\Revit 2022\RevitAPIUI.dll");
        // proxy.GetAssembly($@"C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\Microsoft.CSharp.dll");
        // proxy.GetAssembly($@"{path}\Collections.dll");

        var assembly = proxy.GetAssembly(path);

        var debug = assembly;

        // var myType = assembly.GetType("Engine.IronPythonEngine");
        // Instance = Activator.CreateInstance(myType);
        // CreateEngineInfo = myType.GetMethod("CreateEngine");
        // PostCommandInfo = myType.GetMethod("PostCommand");
        // SuspendInfo = myType.GetMethod("Suspend");
        // ConnectInfo = myType.GetMethod("Connect");
        // DisconnectInfo = myType.GetMethod("Disconnect");
    }

    private static Assembly AssemblyResolve(object sender, ResolveEventArgs args)
    {
        return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.FullName == args.Name);
    }

    public void CreateEngine(UIControlledApplication contrUIApp, UIApplication uiapp)
    {
        CreateEngineInfo.Invoke(Instance, new object[] { contrUIApp, uiapp });
    }
    public void PostCommand(RevitCommandId cmdId)
    {
        PostCommandInfo.Invoke(Instance, new object[] { cmdId });
    }
    public void Suspend()
    {
        SuspendInfo.Invoke(Instance, null);
    }
    public void Connect()
    {
        ConnectInfo.Invoke(Instance, null);
    }
    public void Disconnect()
    {
        DisconnectInfo.Invoke(Instance, null);
    }
}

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
            // Engine.PostCommand(SuspendCommand.CommandId);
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
        IronPythonEngine.CreateEngine(UIControlledApplication, UIApplication);
        IronPythonEngine.PostCommand(ConnectCommand.CommandId);
    }

    public static void OnPortDisconnected(object sender, EventArgs _)
    {
        AppDomain.Unload(Domain);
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
