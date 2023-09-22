using System;
using System.Collections.Generic;
using System.IO;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector;

public static class Python
{
    private static string _userFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static string _pathToPython = @$"{_userFolder}\AppData\Local\Programs\Python\Python311";
    private static string _pathToPydevd = @$"{_userFolder}\OneDrive\repos\PyCharmConnector\pydevd-pycharm";
    private static string _pathToProject = @$"{_userFolder}\OneDrive\repos\pythonProject";
    
    private static dynamic _importlib;
    
    public static void InitializeEngine(UIApplication uiapp)
    {
        Environment.SetEnvironmentVariable(
            "PATH", 
            $"{_pathToPython};{Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine)}", 
            EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable(
            "PYTHONHOME", 
            _pathToPython, 
            EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable(
            "PYTHONPATH", 
            $"{_pathToPython};{Path.Combine(_pathToPython, "Lib")};{Path.Combine(_pathToPython, "DLLs")}",
            EnvironmentVariableTarget.Process);
    }
    
    // -----------------------------------------------------------------------------------------
    // Postable command methods
    // -----------------------------------------------------------------------------------------
    
    public static void ConnectCommand(UIApplication uiapp)
    {
        if (!PythonEngine.IsInitialized)
        {
            Runtime.PythonDLL = "python311.dll";
            PythonEngine.Initialize();
        }
        
        using (var scope = Py.CreateScope("main"))
        {
            scope.Set("uiapp", uiapp);
            string contents = File.ReadAllText($@"{_pathToProject}\connect.py");
            scope.Exec(contents);
            
            // dynamic sys = scope.Import("sys");
            // sys.path.append(_pathToProject);
            // dynamic connect = scope.Import("connect");
            // connect.connect_func();
        }
    }
    
    public static void SuspendCommand()
    {
        // PythonEngine.Compile("",$@"{}\suspend.py",RunFlagType.File);}
    }

    public static void TerminateCommand()
    {
    }
}
