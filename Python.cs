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
    private static readonly string PathToPython = @$"{UserFolder}\AppData\Local\Programs\Python\python-3.11.6-embed-amd64";
    private static readonly string PathToPydevd = @$"{UserFolder}\OneDrive\repos\PyCharmConnector\pydevd-pycharm";
    private static readonly string PathToVenv = @$"{UserFolder}\OneDrive\repos\PythonInsideRevit\venv\Lib\site-packages";
    private static readonly string PathToAssemblies = @$"{UserFolder}\OneDrive\repos\RevitAPI\.cert\bin";
    public static readonly string PathToProject = @$"{UserFolder}\OneDrive\repos\PythonInsideRevit";
    
    private static List<AssemblyName> _assemblies = new();

    public ExternalEvent SuspendExternalEvent;

    public event EventHandler ConnectEvent;
    public event EventHandler SuspendEvent;
    public event EventHandler TerminateEvent;
    public event EventHandler ExceptionRaisedEvent;

    
    private static dynamic _initModule;
    private static IntPtr _threadPointer;

    public Python()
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
        
        UpdateAssemblies();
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
    
    public static bool UpdateAssemblies()
    {
        _assemblies = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName()).ToList();
        
        bool @return = false;
        var files = new DirectoryInfo(PathToAssemblies).GetFiles("*.dll").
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
        var exclude = new[]
        {
            "PyCharmConnector.dll",
            "Python.Runtime.dll",
        };

        var include = new string []
        {
            // "DocumentUpdaterManager.dll",
            // "DynamicModelUpdater.dll",
            // "Collections.dll",
            // "Geometry.dll",
            // "Network.dll",
            // "Utils.dll",
            // "Project.dll",
            // "ExtensibleDataStorage.dll",
            // "ParameterManagementOld.dll",
            // "ParameterManagement.dll",
            // "Tools.dll",
            // "Monitoring.dll",
            // "Excel.dll",
            // "Solution.dll",
            // "Debugging.dll",
            // "FailureHandling.dll",
            // "DocumentUpdaterManager.Data.dll",
            // "Storage.dll",
            // "Worksharing.dll",
            // "UpdaterManagement.dll",
            // "UpdaterManagement.dll",
            // "Coordination.dll",
            // "Coordination.dll",
            // "FilterManager.dll",
            // "Cleanup.dll",
            // "Helpers.dll",
        };
        
        if (include.Contains(file.Name))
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

        return false;
    }

    private static Func<AssemblyName, bool> CompareCodeBase(AssemblyName name)
    {
        return compareName => name.CodeBase.Replace(".DLL", ".dll") == compareName.CodeBase.Replace(".DLL", ".dll");
    }
}
