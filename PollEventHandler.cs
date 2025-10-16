using Autodesk.Revit.UI;
using PyCharmConnector.ExternalEventHandler;

namespace PyCharmConnector;

public class PollEventHandler : Autodesk.Revit.UI.IExternalEventHandler
{
    public void Execute(UIApplication app)
    {
        // Delegate actual work into the Python instance so we keep handler tiny.
        try
        {
            ConnectorApplication.Python?.OnExternalEventTick(app);
        }
        catch
        {
            // swallow - keep handler robust
        }
    }

    public string GetName()
    {
        return "PollEventHandler";
    }
}