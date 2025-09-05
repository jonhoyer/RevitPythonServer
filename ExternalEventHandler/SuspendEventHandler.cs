using System;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector.ExternalEventHandler;

public class SuspendEventHandler : IExternalEventHandler
{
    public void Execute(UIApplication app)
    {
        // if (Python.UpdateAssemblies(app.Application.VersionNumber))
        // {
        //     PythonEngine.ShutdownLight();
        //     PythonEngine.InitializeLight();
        // }
        
        using (Py.GIL())
        {
            try
            {
                ConnectorApplication.Python.InvokeSuspendEvent(app);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
    }

    public string GetName()
    {
        return "SuspendEventHandler";
    }
}