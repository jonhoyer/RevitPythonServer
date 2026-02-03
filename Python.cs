using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.Collections.Generic;
using System.IO;

namespace PyCharmConnector;

public class PythonProxy
{
    public string BaseFolder = Paths.BaseFolder;
    public string PathToPython = Paths.PathToPython;
    public string PathToLib = Paths.PathToLib;
    public string PathToScripts = Paths.PathToScripts;
    public string PathToPyCharm = Paths.PathToPyCharm;
    public string PathToPydevd = Paths.PathToPydevd;
    public string PathToHelpers = Paths.PathToHelpers;

    public string AssemblyPath
    {
        get => AssemblyFileMonitor.DirectoryPath;
        set => AssemblyFileMonitor.DirectoryPath = value;
    }
}


public static class Python
{
    private static IntPtr _threadPointer;

    internal static dynamic sys;
    internal static dynamic builtins;
    internal static dynamic inspect;
    internal static dynamic main;

    internal static Dictionary<string, Dictionary<string, dynamic>> FixtureValues = new();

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

        using (Py.GIL())
        {
            sys = Py.Import("sys");
            builtins = Py.Import("builtins");
            inspect = Py.Import("inspect");
            main = Py.Import("main");
        }
    }

    public static dynamic SetupVariables(UIApplication app)
    {
        sys.path.append(Paths.PathToLib);
        sys.path.append(Paths.PathToPydevd);
        sys.path.append(Paths.PathToHelpers);

        // FixtureValues = new();

        dynamic main = Py.Import("main");
        dynamic revit = Py.Import("revit");

        main.__builtins__.__setitem__("__python__", new PythonProxy());
        main.__builtins__.__setitem__("__python__", new PythonProxy());

        main.__builtins__.__setitem__("__revit__", app);
        revit.__revit__ = app;

        main.__builtins__.__setitem__("uidoc", app?.ActiveUIDocument);
        revit.uidoc = app?.ActiveUIDocument;

        main.__builtins__.__setitem__("doc", app?.ActiveUIDocument?.Document);
        revit.doc = app?.ActiveUIDocument?.Document;

        main.__builtins__.__setitem__("selection", new PyList());

        if (app?.ActiveUIDocument is { } uidoc
           && uidoc.Document is { IsValidObject: true} doc 
           && uidoc.Selection?.GetElementIds() is { Count: > 0 } ids)
            foreach (var id in ids)
                main.__builtins__["selection"].append(doc.GetElement(id));

        revit.selection = main.__builtins__.__getitem__("selection");

        return sys;
    }

    public static void Dispose()
    {
        PythonEngine.EndAllowThreads(_threadPointer);
        PythonEngine.Shutdown();
    }
}
