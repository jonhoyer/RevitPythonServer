using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.IO;

namespace PyCharmConnector;

public static class Python
{
    private static IntPtr _threadPointer;

    public static void Setup()
    {
        Environment.SetEnvironmentVariable(
            "PYTHONHOME",
            Paths.PathToPython,
            EnvironmentVariableTarget.Process);

        Environment.SetEnvironmentVariable(
            "PYTHONPATH", 
            $"{Paths.PathToPython};{Path.Combine(Paths.PathToPython, "Lib")};{Path.Combine(Paths.PathToPython, "DLLs")}",
            EnvironmentVariableTarget.Process);
        
        Runtime.PythonDLL = @$"{Paths.PathToPython}\{Paths.PythonVersion}.dll";
        PythonEngine.Initialize();
        _threadPointer = PythonEngine.BeginAllowThreads();
    }

    public static dynamic SetupVariables(UIApplication app)
    {
        dynamic sys = Py.Import("sys");

        sys.path.append(Paths.PathToLib);
        // sys.path.append(Paths.PathToScripts);

        sys.path.append(Paths.PathToPydevd);
        sys.path.append(Paths.PathToHelpers);

        dynamic main = Py.Import("main");

        main.__builtins__.__setitem__("__revit__", app);
        main.__builtins__.__setitem__("uidoc", app?.ActiveUIDocument);
        main.__builtins__.__setitem__("doc", app?.ActiveUIDocument?.Document);
        main.__builtins__.__setitem__("selection", new PyList());
        if(app?.ActiveUIDocument is { } uidoc
           && uidoc.Document is { IsValidObject: true} doc 
           && uidoc.Selection?.GetElementIds() is { Count: > 0 } ids)
            foreach (var id in ids)
                main.__builtins__["selection"].append(doc.GetElement(id));

        return sys;
    }

    public static void Dispose()
    {
        PythonEngine.EndAllowThreads(_threadPointer);
        PythonEngine.Shutdown();
    }
}
