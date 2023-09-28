using System;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector.ExternalEventHandler;

public class ConnectEventHandler : IExternalEventHandler
{
    public void Execute(UIApplication app)
    {
        PythonEngine.Initialize();
        TerminateEventHandler.ThreadPointer = PythonEngine.BeginAllowThreads();
        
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