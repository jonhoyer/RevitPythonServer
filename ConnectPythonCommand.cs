using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace PyCharmConnector;

[Autodesk.Revit.Attributes.Transaction(Autodesk.Revit.Attributes.TransactionMode.Manual)]
public class ConnectPythonCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        try
        {
            if (ConnectorApplication.Python?.SuspendExternalEvent != null)
            {
                ConnectorApplication.Python.ConnectExternalEvent.Raise();
                return Result.Succeeded;
            }
            else
            {
                TaskDialog.Show("Connect Python", "ConnectExternalEvent is not initialized.");
                return Result.Failed;
            }
        }
        catch (System.Exception ex)
        {
            TaskDialog.Show("Connect Python", $"An error occurred: {ex.Message}");
            return Result.Failed;
        }
    }
}
