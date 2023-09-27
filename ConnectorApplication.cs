using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using System;
using PyCharmConnector.Commands;

namespace PyCharmConnector;

// ReSharper disable once ClassNeverInstantiated.Global
public class ConnectorApplication : IExternalApplication
{
    private static readonly PortMonitor Monitor = new(9001);
    internal static readonly Python Python = new();

    public Result OnStartup(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized += OnApplicationInitialized;
        
        Monitor.PortConnected += OnPortConnected;
        Monitor.PortDisconnected += OnPortDisconnected;
        
        PanelBuilder.BuildRibbonPanel(app);

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized -= OnApplicationInitialized;
        
        Monitor.PortConnected -= OnPortConnected;
        Monitor.PortDisconnected -= OnPortDisconnected;
        
        Monitor.Dispose();

        return Result.Succeeded;
    }

    private static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        CommandInvoker.UiApplication = new UIApplication((Application)sender);
        Monitor.StartThread();
    }

    private static void OnPortConnected(object sender, EventArgs eventArgs)
    {
        CommandInvoker.PostCommand(ConnectCommand.CommandId);
    }

    private static void OnPortDisconnected(object sender, EventArgs eventArgs)
    {
        CommandInvoker.PostCommand(TerminateCommand.CommandId);
    }
}
