using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Engine;

namespace Engine.Commands;

[Regeneration(RegenerationOption.Manual)]
[Transaction(TransactionMode.Manual)]
public class SuspendCommand : IExternalCommand
{
    public static RevitCommandId CommandId = RevitCommandId.LookupCommandId("CustomCtrl_%CustomCtrl_%Add-Ins%PyCharm%SuspendButton");

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        IronPythonEngine.Suspended = true;

        IronPythonEngine.ExecuteCompiledScript("Engine.Scripts.suspend.py");

        return Result.Succeeded;
    }
}

