using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.Revit.UI;
using Python.Runtime;

// ReSharper disable EventNeverSubscribedTo.Global
// ReSharper disable UnusedMember.Global

namespace PyCharmConnector;

public class Python
{
    private static readonly string UserFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static readonly string RepoFolder = @$"{UserFolder}\source\repos\fireschnupfen";

    private static readonly string PathToPydevd = @$"{RepoFolder}\PyCharmConnector\pydevd-pycharm";

    public static readonly string PathToProject = @$"{RepoFolder}\PythonInsideRevit";
    private static readonly string PathToVenv = @$"{RepoFolder}\PythonInsideRevit\venv\Lib\site-packages";

    private static readonly string PathToPython = @$"{UserFolder}\AppData\Local\Programs\Python\python-3.11.6-embed-amd64";
    
    private static List<AssemblyName> _assemblies = new();

    public ExternalEvent SuspendExternalEvent;

    public event EventHandler ConnectEvent;
    public event EventHandler SuspendEvent;
    public event EventHandler TerminateEvent;
    public event EventHandler ExceptionRaisedEvent;

    
    private static dynamic _initModule;
    private static IntPtr _threadPointer;

    public Python(string version)
    {
        // Environment.SetEnvironmentVariable(
        //     "PATH", 
        //     $"{PathToPython};{Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine)}", 
        //     EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable(
            "PYTHONHOME", 
            PathToPython, 
            EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable(
            "PYTHONPATH", 
            $"{PathToPython};{Path.Combine(PathToPython, "Lib")};{Path.Combine(PathToPython, "DLLs")}",
            EnvironmentVariableTarget.Process);
        
        UpdateAssemblies(version);
        Runtime.PythonDLL = @$"{UserFolder}\AppData\Local\Programs\Python\python-3.11.6-embed-amd64\python311.dll";
        PythonEngine.Initialize();
        _threadPointer = PythonEngine.BeginAllowThreads();
            
        using (Py.GIL())
        {
            dynamic sys = Py.Import("sys");
            sys.path.append(PathToProject);
            sys.path.append(PathToPydevd);
            sys.path.append(PathToVenv);
        }
    }

    public void Dispose()
    {
        PythonEngine.EndAllowThreads(_threadPointer);
        PythonEngine.Shutdown();
    }
    
    public void InvokeConnectEvent(UIApplication uiApp)
    {
        _initModule = Py.Import("init");
        _initModule.Set("python", this);
        _initModule.Set("uiapp", uiApp);
        _initModule.settrace();
        
        ConnectEvent?.Invoke(uiApp, EventArgs.Empty);
    }
    
    public void InvokeSuspendEvent(UIApplication uiApp)
    {
        SuspendEvent?.Invoke(uiApp, EventArgs.Empty);
    }
    
    public void InvokeExceptionRaisedEvent(UIApplication uiApp)
    {
        ExceptionRaisedEvent?.Invoke(uiApp, EventArgs.Empty);
    }
    
    public void InvokeTerminateEvent(UIApplication uiApp)
    {
        TerminateEvent?.Invoke(uiApp, EventArgs.Empty);
    }
    
    public static bool UpdateAssemblies(string version)
    {

        _assemblies = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName()).ToList();
        
        bool @return = false;

        var assemblyFolder = version switch
        {
            "2022" => "C:\\Users\\hoyer\\AppData\\Roaming\\Autodesk\\Revit\\Addins\\2022\\HuK",
            "2023" => "C:\\Users\\hoyer\\AppData\\Roaming\\Autodesk\\Revit\\Addins\\2023\\HuK",
            "2024" => "C:\\Users\\hoyer\\AppData\\Roaming\\Autodesk\\Revit\\Addins\\2024\\HuK",
        };

        var files = new DirectoryInfo(assemblyFolder).GetFiles("*.dll").
            OrderBy(f => new Version(FileVersionInfo.GetVersionInfo(f.FullName).FileVersion));

        foreach (var file in files)
        {
            if (LoadAssemblyFile(file))
            {
                @return = true;
            }
        }
        return @return;
    }
    
    private static bool LoadAssemblyFile(FileInfo file)
    {
        var fileName = AssemblyName.GetAssemblyName(file.FullName);
        var sameName = _assemblies.Where(a => a.Name == fileName.Name).ToList();
        if (sameName.Any())
        {
            var sameCodeBase = sameName.Where(CompareCodeBase(fileName)).ToList();
            if (sameCodeBase.Any())
            {
                var newest = sameCodeBase.OrderBy(a => a.Version).Last();
                if (newest.Version >= fileName.Version)
                {
                    return false;
                }
            }
        }

        try
        {
            Assembly.Load(File.ReadAllBytes(file.FullName));
        }
        catch (Exception)
        {
        }
            
        return true;
    }


    private static Func<AssemblyName, bool> CompareCodeBase(AssemblyName name)
    {
        return compareName => name.CodeBase.Replace(".DLL", ".dll") == compareName.CodeBase.Replace(".DLL", ".dll");
    }
}
