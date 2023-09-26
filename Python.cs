using System;
using System.IO;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector;

public static class Python
{
    private static string _userFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static string _pathToPython = @$"{_userFolder}\AppData\Local\Programs\Python\Python311";
    private static string _pathToPydevd = @$"{_userFolder}\OneDrive\repos\PyCharmConnector\pydevd-pycharm";
    private static string _pathToProject = @$"{_userFolder}\OneDrive\repos\PyCharmConnector\pythonProject";
    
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

        using (Py.GIL())
        {
            dynamic sys = Py.Import("sys");
            sys.path.append(_pathToProject);
            sys.path.append(_pathToPydevd);

            dynamic connect = Py.Import("connect");
            connect.Set("uiapp", uiapp);
            try
            {
                connect.connect_func();
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }

        // ExecuteScript($@"{_pathToProject}\connect.py");
    }
    
    public static void SuspendCommand()
    {
    }

    public static void TerminateCommand()
    {
    }
}
