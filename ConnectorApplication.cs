using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.Linq;
using System.Net.NetworkInformation;

namespace PyCharmConnector;

public class ConnectorApplication : IExternalApplication
{
    public Result OnStartup(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized += OnApplicationInitialized;

        Paths.Setup();
        Python.Setup();

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized -= OnApplicationInitialized;

        try
        {
            Python.Dispose();
        }
        catch
        {
        }

        return Result.Succeeded;
    }

    private static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        using (Py.GIL())
        {
            Python.SetupVariables(new UIApplication(sender as Application));

            Python.sys.path.append("C:\\Users\\hoyer\\source\\repos\\fireschnupfen\\PythonBridgeProject");
            dynamic remote_execution_bridge = Py.Import("remote_execution_bridge");

            remote_execution_bridge.initialize_bridge_event();
            remote_execution_bridge.start_background_server();
        }
    }
}
