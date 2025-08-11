using System;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector.ExternalEventHandler;

public class ConnectEventHandler : IExternalEventHandler
{
    public void Execute(UIApplication app)
    {
        using (Py.GIL())
        {
            try
            {
                ConnectorApplication.Python.Settrace(app);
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
