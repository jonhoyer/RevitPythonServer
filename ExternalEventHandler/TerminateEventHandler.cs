using System;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector.ExternalEventHandler;

public class TerminateEventHandler : IExternalEventHandler
{
    internal static IntPtr ThreadPointer;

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

        PythonEngine.EndAllowThreads(ThreadPointer);
        PythonEngine.Shutdown();
    }

    public string GetName()
    {
        return "TerminateEventHandler";
    }
}