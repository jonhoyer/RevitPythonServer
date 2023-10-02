using System;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector.ExternalEventHandler;

public class ConnectEventHandler : IExternalEventHandler
{
    private static bool _firstConnection = true;
    
    public void Execute(UIApplication app)
    {
        if (!_firstConnection)
        {
            PythonEngine.InitializeLight();
        }
        else
        {
            _firstConnection = false;
        }
        
        using (Py.GIL())
        {
            try
            {
                ConnectorApplication.Python.InvokeConnectEvent(app);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
    }

    public string GetName()
    {
        return "ConnectEventHandler";
    }
}