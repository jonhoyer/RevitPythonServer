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
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }

        try
        {
            // Stop poll thread first (it uses ExternalEvent)
            ConnectorApplication.Python.StopPollThread();
            ConnectorApplication.Python.PollExternalEvent?.Dispose();
        }
        catch { /* ignore */ }
    }

    public string GetName()
    {
        return "TerminateEventHandler";
    }
}