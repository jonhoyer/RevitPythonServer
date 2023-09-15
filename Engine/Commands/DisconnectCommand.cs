using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Engine.Commands;

[Regeneration(RegenerationOption.Manual)]
[Transaction(TransactionMode.Manual)]
public class DisconnectCommand : IExternalCommand
{
    public static RevitCommandId CommandId = RevitCommandId.LookupCommandId("CustomCtrl_%CustomCtrl_%Add-Ins%PyCharm%DisconnectButton");

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        IronPythonEngine.ExecuteCompiledScript("Engine.Scripts.shutdown.py");

        return Result.Succeeded;
    }
}
