using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Engine;

namespace PyCharmConnector.Commands;

[Regeneration(RegenerationOption.Manual)]
[Transaction(TransactionMode.Manual)]
public class DisconnectCommand : IExternalCommand
{
    public static RevitCommandId CommandId = RevitCommandId.LookupCommandId("CustomCtrl_%CustomCtrl_%Add-Ins%PyCharm%DisconnectButton");

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        IronPythonEngine.Disconnect();

        return Result.Succeeded;
    }
}
