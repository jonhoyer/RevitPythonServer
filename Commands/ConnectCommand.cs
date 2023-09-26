using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace PyCharmConnector.Commands;

[Regeneration(RegenerationOption.Manual)]
[Transaction(TransactionMode.Manual)]
public class ConnectCommand : IExternalCommand
{
    public static RevitCommandId CommandId = RevitCommandId.LookupCommandId("CustomCtrl_%CustomCtrl_%Add-Ins%PyCharm%ConnectButton");

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        // Python.ConnectCommand(commandData.Application);

        ConnectorApplication.SecondThread.Start();
        
        return Result.Succeeded;
    }
}
