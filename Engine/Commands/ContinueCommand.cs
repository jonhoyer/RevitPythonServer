using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Engine.Commands;

[Regeneration(RegenerationOption.Manual)]
[Transaction(TransactionMode.Manual)]
public class ContinueCommand : IExternalCommand
{
    public static RevitCommandId CommandId = RevitCommandId.LookupCommandId("CustomCtrl_%CustomCtrl_%Add-Ins%PyCharm%ContinueButton");

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        IronPythonEngine.Suspended = false;

        return Result.Succeeded;
    }
}

