using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace PyCharmConnector.Commands;

[Regeneration(RegenerationOption.Manual)]
[Transaction(TransactionMode.Manual)]
public class DisconnectCommand : IExternalCommand
{
    public static RevitCommandId CommandId = RevitCommandId.LookupCommandId("CustomCtrl_%CustomCtrl_%Add-Ins%PyCharm%DisconnectButton");

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        ConnectorApplication.Engine.TerminateCommand();

        return Result.Succeeded;
    }
}
