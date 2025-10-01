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
                dynamic pydevd = Py.Import("pydevd_pycharm");
                pydevd.stoptrace();

                app.Idling -= ConnectorApplication.Python.OnIdling;
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
    }

    public string GetName()
    {
        return "TerminateEventHandler";
    }
}