using System;
using System.IO;
using System.Reflection;
using Autodesk.Revit.UI;
using PyCharmConnector.Commands;
using Python.Runtime;
// ReSharper disable EventNeverSubscribedTo.Global
// ReSharper disable UnusedMember.Global

namespace PyCharmConnector;

public class Python
{
    private static readonly string UserFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static readonly string PathToPython = @$"{UserFolder}\AppData\Local\Programs\Python\Python311";
    private static readonly string PathToPydevd = @$"{UserFolder}\OneDrive\repos\PyCharmConnector\pydevd-pycharm";
    private static readonly string PathToProject = @$"{UserFolder}\OneDrive\repos\PyCharmConnector\pythonProject";
    
    public event EventHandler ConnectEvent;
    public event EventHandler SuspendEvent;
    public event EventHandler TerminateEvent;
    
    public Python()
    {
        Environment.SetEnvironmentVariable(
            "PATH", 
            $"{PathToPython};{Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine)}", 
            EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable(
            "PYTHONHOME", 
            PathToPython, 
            EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable(
            "PYTHONPATH", 
            $"{PathToPython};{Path.Combine(PathToPython, "Lib")};{Path.Combine(PathToPython, "DLLs")}",
            EnvironmentVariableTarget.Process);
        
        Runtime.PythonDLL = "python311.dll";
    }

    public void InvokeConnectEvent(UIApplication uiApp)
    {
        var asmb = Assembly.Load(
            System.IO.File.ReadAllBytes(
                @"C:\Users\jonho\OneDrive\repos\RevitAPI\.cert\bin\Geometry.dll"));
        
        dynamic sys = Py.Import("sys");
        sys.path.append(PathToProject);
        sys.path.append(PathToPydevd);

        dynamic init = Py.Import("init");
        init.Set("python", this);
        init.Set("uiapp", uiApp);
        init.settrace();
        
        ConnectEvent?.Invoke(uiApp, EventArgs.Empty);
    }
    
    public void InvokeSuspendEvent(UIApplication uiApp)
    {
        SuspendEvent?.Invoke(uiApp, EventArgs.Empty);
    }
    
    public void InvokeTerminateEvent(UIApplication uiApp)
    {
        TerminateEvent?.Invoke(uiApp, EventArgs.Empty);
    }
    
    public void PostSuspendCommand()
    {
        CommandInvoker.PostCommand(SuspendCommand.CommandId);
    }
}
