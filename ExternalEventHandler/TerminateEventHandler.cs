using System;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector.ExternalEventHandler;

public class TerminateEventHandler : IExternalEventHandler
{
    public void Execute(UIApplication app)
    {
        using (Py.GIL())
        {
            try
            {
                ConnectorApplication.Python.InvokeTerminateEvent(app);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
        
        PythonEngine.ShutdownLight();
    }

    public string GetName()
    {
        return "TerminateEventHandler";
    }
}