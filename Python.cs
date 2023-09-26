using System;
using System.IO;
using Autodesk.Revit.UI;
using Python.Runtime;

namespace PyCharmConnector;

public class Python
{
    public event EventHandler ConnectEvent;
    public event EventHandler SuspendEvent;
    
    private static string _userFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static string _pathToPython = @$"{_userFolder}\AppData\Local\Programs\Python\Python311";
    private static string _pathToPydevd = @$"{_userFolder}\OneDrive\repos\PyCharmConnector\pydevd-pycharm";
    private static string _pathToProject = @$"{_userFolder}\OneDrive\repos\PyCharmConnector\pythonProject";
    
    private UIApplication UIApplication;
    
    public Python(UIApplication uiapp)
    {
        UIApplication = uiapp;
        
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
        
        if (!PythonEngine.IsInitialized)
        {
            Runtime.PythonDLL = "python311.dll";
            PythonEngine.Initialize();
            PythonEngine.BeginAllowThreads();
        }
    }

    public void InvokeConnectEvent()
    {
        try
        {
            using (Py.GIL())
            {
                ConnectEvent?.Invoke(UIApplication, EventArgs.Empty);
            }
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
        }
    }
    
    public void InvokeSuspendEvent()
    {
        try
        {
            using (Py.GIL())
            {
                SuspendEvent?.Invoke(UIApplication, EventArgs.Empty);
            }
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
        }
    }

    public void ConnectCommand(UIApplication uiApplication)
    {
        using (Py.GIL())
        {
            dynamic sys = Py.Import("sys");
            sys.path.append(_pathToProject);
            sys.path.append(_pathToPydevd);

            dynamic connect = Py.Import("connect");
            connect.Set("python", this);
            try
            {
                connect.connect_func();
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
    }
}
