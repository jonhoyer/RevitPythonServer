using Autodesk.Revit.UI;
using Autodesk.Revit.DB;

namespace PyCharmConnector;

public class CommandAvail : IExternalCommandAvailability
{
    public CommandAvail()
    {
    }

    public bool IsCommandAvailable(UIApplication uiApp, CategorySet selectedCategories)
    {
        return true;
    }
}
