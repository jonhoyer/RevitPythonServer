using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.Revit.UI;
using Python.Runtime;
// ReSharper disable EventNeverSubscribedTo.Global

namespace PyCharmConnector;

public class Python
{
    private static readonly string UserFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static readonly string PathToPython = @$"{UserFolder}\AppData\Local\Programs\Python\Python311";
    private static readonly string PathToPydevd = @$"{UserFolder}\OneDrive\repos\PyCharmConnector\pydevd-pycharm";
    private static readonly string PathToProject = @$"{UserFolder}\OneDrive\repos\PyCharmConnector\pythonProject";
    private static readonly string PathToAssmeblies = @$"{UserFolder}\OneDrive\repos\RevitAPI\.cert\bin";
    private static readonly Dictionary<string, Version> Assemblies = new();

    // ReSharper disable once NotAccessedField.Global
    public ExternalEvent SuspendExternalEvent;

    public event EventHandler ConnectEvent;
    public event EventHandler SuspendEvent;
    public event EventHandler TerminateEvent;
    
    private static dynamic _initModule;
    private static IntPtr _threadPointer;
    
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
        PythonEngine.Initialize();
        _threadPointer = PythonEngine.BeginAllowThreads();
                
        using (Py.GIL())
        {
            dynamic sys = Py.Import("sys");
            sys.path.append(PathToProject);
            sys.path.append(PathToPydevd);

            _initModule = Py.Import("init");
            _initModule.Set("python", this);
        }
    }

    public void Dispose()
    {
        PythonEngine.EndAllowThreads(_threadPointer);
        PythonEngine.Shutdown();
    }
    
    public void InvokeConnectEvent(UIApplication uiApp)
    {
        foreach (var file in new DirectoryInfo(PathToAssmeblies).GetFiles("*.dll"))
        {
            LoadAssemblyFile(file);
        }
                
        _initModule.Set("uiapp", uiApp);
        _initModule.settrace();
        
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
    
    private static void LoadAssemblyFile(FileInfo file)
    {
        var exclude = new[]
        {
            "PyCharmConnector.dll",
            "Python.Runtime.dll",
        };
        if (!exclude.Contains(file.Name))
        {
            var version = new Version(FileVersionInfo.GetVersionInfo(file.FullName).FileVersion);
            if (Assemblies.TryGetValue(file.Name, out var oldVersion))
            {
                if (version <= oldVersion)
                {
                    return;
                }
            }
            Assembly.Load(File.ReadAllBytes(file.FullName));
            Assemblies[file.Name] = version;
        }
    }
}
