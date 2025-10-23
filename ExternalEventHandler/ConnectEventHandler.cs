using System;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector.ExternalEventHandler;

public class ConnectEventHandler : IExternalEventHandler
{
    public void Execute(UIApplication app)
    {
        /*using (Py.GIL())
        {
            try
            {
                dynamic main = Py.Import("main");
                main.Set("python", ConnectorApplication.Python);
                main.Set("uiapp", app);

                dynamic pydevd = Py.Import("pydevd_pycharm");
                dynamic settrace = pydevd.settrace;

                settrace(host: "localhost", port: Python.PortNumber, stdoutToServer: true, stderrToServer: true, suspend: false);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }*/

        // Create poll external event and start background thread that continuously raises it.
        try
        {
            ConnectorApplication.Python.PollExternalEvent = ExternalEvent.Create(new PollEventHandler());
            ConnectorApplication.Python.StartPollThread();
        }
        catch { /* ignore */ }
    }

    public string GetName()
    {
        return "ConnectEventHandler";
    }
}
