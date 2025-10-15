using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Python.Runtime;

namespace PyCharmConnector;

public class Python
{
    public static readonly string PathToProject = @$"C:\Users\hoyer\source\repos\fireschnupfen\PythonProject";
    public static readonly string PathToVenv = @$"{PathToProject}\venv\Lib\site-packages";

    private static readonly string UserFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static readonly string PathToScripts = @$"C:\Users\hoyer\source\repos\fireschnupfen\PyCharmConnector\Scripts";
    private static readonly string PathToPydevd = @$"C:\Program Files\JetBrains\PyCharm 2024.3.6\debug-eggs\pydevd-pycharm";
    private static readonly string PathToPython = @$"{UserFolder}\AppData\Local\Programs\Python\python-3.11.6-embed-amd64";

    public static string SuspendFileFolder = @"C:\Users\hoyer\source\repos\fireschnupfen\PyCharmConnector\Scripts\";
    public static string SuspendFilePath = @"C:\Users\hoyer\source\repos\fireschnupfen\PyCharmConnector\Scripts\suspend.py";

    public ExternalEvent ConnectExternalEvent;
    public ExternalEvent SuspendExternalEvent;
    public ExternalEvent RunScriptExternalEvent;
    public ExternalEvent TerminateExternalEvent;
    
    private static IntPtr _threadPointer;
    public static int PortNumber;

    private dynamic sys;
    private dynamic pydevd;

    public bool ReferencedDllChanged;
    public string AssembliesDirectoryPath
    {
        get => DllFileChangeMonitor.DirectoryPath;
        set => DllFileChangeMonitor.DirectoryPath = value;
    }

    public Python(string version)
    {
        Environment.SetEnvironmentVariable(
            "PYTHONHOME", 
            PathToPython, 
            EnvironmentVariableTarget.Process);

        Environment.SetEnvironmentVariable(
            "PYTHONPATH", 
            $"{PathToPython};{Path.Combine(PathToPython, "Lib")};{Path.Combine(PathToPython, "DLLs")}",
            EnvironmentVariableTarget.Process);
        
        // UpdateAssemblies(version);

        Runtime.PythonDLL = @$"{PathToPython}\python311.dll";
        PythonEngine.Initialize();
        _threadPointer = PythonEngine.BeginAllowThreads();
            
        using (Py.GIL())
        {
            sys = Py.Import("sys");
            sys.path.append(PathToScripts);
            sys.path.append(PathToProject);
            sys.path.append(PathToPydevd);
            sys.path.append(PathToVenv);
            pydevd = Py.Import("pydevd_pycharm");
        }
    }

    public void Dispose()
    {
        PythonEngine.EndAllowThreads(_threadPointer);
        PythonEngine.Shutdown();
    }

    public void OnIdling(object sender, IdlingEventArgs e)
    {
        if (ReferencedDllChanged)
        {
            PythonEngine.ShutdownLight();
            PythonEngine.InitializeLight();
        }

        ReferencedDllChanged = false;

        using (Py.GIL())
        {
            try
            {
                dynamic myModule = Py.Import("main");
                PyObject localDict = myModule.GetAttr("__dict__");
                PythonEngine.Exec("pass", null, localDict);
            }
            catch (Exception)
            {
            }
        }
    }
}
