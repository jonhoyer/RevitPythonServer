using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.Collections.Generic;
using System.IO;

namespace PyCharmConnector;

public static class Python
{
    private static IntPtr _threadPointer;

    public static void Setup(FileInfo python)
    {
        var venvPath = python.Directory.Parent.FullName;
        var pythonDll = python.FullName;

        Runtime.PythonDLL = pythonDll;

        Environment.SetEnvironmentVariable("PYTHONHOME", venvPath);
        Environment.SetEnvironmentVariable("PYTHONPATH", null);

        PythonEngine.Initialize();
        _threadPointer = PythonEngine.BeginAllowThreads();

        using (Py.GIL())
        {
            dynamic site = Py.Import("site");
            string sitePackages = Path.Combine(venvPath, "Lib", "site-packages");
            site.addsitedir(sitePackages);
        }
    }

    public static void Dispose()
    {
        try
        {
            PythonEngine.EndAllowThreads(_threadPointer);
            PythonEngine.Shutdown();
        }
        catch (Exception ex)
        {
            Logger.Error("Error disposing Python engine.", ex);
        }
    }

    public static void SetupUIApp(UIApplication app)
    {
        dynamic module = Py.Import("revit_rpc");
        module.__builtins__.__setitem__("__revit__", app);
    }

    public static void SetupView(View activeView)
    {
        dynamic module = Py.Import("revit_rpc");
        module.__builtins__.__setitem__("view", activeView);
        module.__builtins__.__setitem__("doc", activeView?.Document);
        module.__builtins__.__setitem__("uidoc", new UIDocument(activeView?.Document));
    }

    public static void SetupSelection(Document doc, ISet<ElementId> selectedIds)
    {
        dynamic module = Py.Import("revit_rpc");
        module.__builtins__.__setitem__("selection", new PyList());
        foreach (var id in selectedIds)
            module.__builtins__["selection"].append(doc.GetElement(id));
    }
}
