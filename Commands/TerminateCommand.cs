using System;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector.Commands;

[Regeneration(RegenerationOption.Manual)]
[Transaction(TransactionMode.Manual)]
public class TerminateCommand : IExternalCommand
{
    public static readonly RevitCommandId CommandId = RevitCommandId.LookupCommandId("CustomCtrl_%CustomCtrl_%Add-Ins%PyCharm%DisconnectButton");

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        using (Py.GIL())
        {
            try
            {
                ConnectorApplication.Python.InvokeTerminateEvent(commandData.Application);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }

        return Result.Succeeded;
    }
}
