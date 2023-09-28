using System;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector.Commands;

[Regeneration(RegenerationOption.Manual)]
[Transaction(TransactionMode.Manual)]
public class ConnectCommand : IExternalCommand
{
    public static readonly RevitCommandId CommandId = RevitCommandId.LookupCommandId("CustomCtrl_%CustomCtrl_%Add-Ins%PyCharm%ConnectButton");

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        PythonEngine.Initialize();
        TerminateCommand.ThreadPointer = PythonEngine.BeginAllowThreads();
        
        using (Py.GIL())
        {
            try
            {
                ConnectorApplication.Python.InvokeConnectEvent(commandData.Application);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
        
        return Result.Succeeded;
    }
}
