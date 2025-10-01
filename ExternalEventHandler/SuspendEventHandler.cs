using System;
using System.Linq;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector.ExternalEventHandler;

public class SuspendEventHandler : IExternalEventHandler
{
    public void Execute(UIApplication uiapp)
    {
        // if (Python.UpdateAssemblies(app.Application.VersionNumber))
        // {
        //     PythonEngine.ShutdownLight();
        //     PythonEngine.InitializeLight();
        // }
        
        using (Py.GIL())
        {
            try
            {
                dynamic main = Py.Import("main");

                main.python = ConnectorApplication.Python;
                main.uiapp = uiapp;
                main.uidoc = uiapp.ActiveUIDocument;
                main.doc = uiapp.ActiveUIDocument?.Document;
                main.sel = new PyList();
                foreach (var id in uiapp.ActiveUIDocument?.Selection?.GetElementIds().ToList() ?? new())
                    main.sel.append(main.doc.GetElement(id));

                dynamic sys = Py.Import("sys");
                dynamic importlib = Py.Import("importlib");

                sys.path.append(Python.SuspendFileFolder);

                if (sys.path.__contains__("suspend"))
                    importlib.ToPython.reload(sys.modules["suspend"]);
                else
                    Py.Import("suspend");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
    }

    public string GetName()
    {
        return "SuspendEventHandler";
    }
}