using System;
using System.Collections.Generic;
using System.IO;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector;

public static class Python
{ 
    public static void Main(UIApplication uiapp)
    {
        // Setup all paths before initializing Python engine
        string userFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string pathToPython = @$"{userFolder}\AppData\Local\Programs\Python\Python311";
        string pathToProject = @$"{userFolder}\OneDrive\repos\pythonProject";

        Environment.SetEnvironmentVariable(
            "PATH", 
            $"{pathToPython};{Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine)}", 
            EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable(
            "PYTHONHOME", 
            pathToPython, 
            EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable(
            "PYTHONPATH", 
            $"{pathToProject};{Path.Combine(pathToPython, "Lib")};{Path.Combine(pathToPython, "DLLs")}",
            EnvironmentVariableTarget.Process);
        
        Runtime.PythonDLL = "python311.dll";
        
        PythonEngine.Initialize();
        using (Py.GIL())
        {
            dynamic sys = Py.Import("sys");
            sys.path.append(pathToProject);

            dynamic connect = Py.Import("connect");
            connect.connect_func(uiapp);
        }
        PythonEngine.Shutdown();
    }
}
