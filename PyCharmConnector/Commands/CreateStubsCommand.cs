using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace PyCharmConnector.Commands
{
    [Regeneration(RegenerationOption.Manual)]
    [Transaction(TransactionMode.Manual)]
    public class CreateStubsCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (ExternalApplication.Engine == null)
            {
                ExternalApplication.Engine = new();
            }

            ExternalApplication.Engine.ExecuteCompiledScript("PyCharmConnector.Commands.Scripts.create_stubs.py");
            return Result.Succeeded;
        }
    }
}
