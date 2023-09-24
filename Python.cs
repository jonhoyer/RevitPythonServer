using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    
    private static PyModule _scope;
    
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

    public static PyObject ExecuteScript(string file)
    {
        PyObject p = PythonEngine.Compile(File.ReadAllText(file), file, RunFlagType.File);
        try
        {
            return _scope.Execute(p);
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
            return null;
        }
    }
    
    public static void ExecScript(string file)
    {
        try
        {
            var obj = _scope.Exec(File.ReadAllText(file));
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
        }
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

        _scope = Py.CreateScope("script");
        _scope.Set("uiapp", uiapp);
        
        dynamic sys = _scope.Import("sys");
        sys.path.append(_pathToProject);
        sys.path.append(_pathToPydevd);

        dynamic connect = _scope.Import("connect");
        connect.Set("uiapp", uiapp);
        try
        {
            connect.connect_func();
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
        }

        // ExecuteScript($@"{_pathToProject}\connect.py");
    }
    
    public static void SuspendCommand()
    {
        ExecuteScript($@"{_pathToProject}\suspend.py");
    }

    public static void TerminateCommand()
    {
        _scope.Dispose();
    }
}
