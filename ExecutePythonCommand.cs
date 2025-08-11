using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace PyCharmConnector;

[Autodesk.Revit.Attributes.Transaction(Autodesk.Revit.Attributes.TransactionMode.Manual)]
public class ExecutePythonCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        try
        {
            if (ConnectorApplication.Python?.RunScriptExternalEvent != null)
            {
                ConnectorApplication.Python.RunScriptExternalEvent.Raise();
                return Result.Succeeded;
            }
            else
            {
                TaskDialog.Show("Suspend Python", "RunScriptExternalEvent is not initialized.");
                return Result.Failed;
            }
        }
        catch (System.Exception ex)
        {
            TaskDialog.Show("Execute Python", $"An error occurred: {ex.Message}");
            return Result.Failed;
        }
    }
}
