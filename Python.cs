using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Autodesk.Revit.UI;
using Python.Runtime;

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
            "2022" => "C:\\Users\\hoyer\\AppData\\Roaming\\Autodesk\\Revit\\Addins\\2022\\RevitAutomationTables",
            "2023" => "C:\\Users\\hoyer\\AppData\\Roaming\\Autodesk\\Revit\\Addins\\2023\\RevitAutomationTables",
            "2024" => "C:\\Users\\hoyer\\AppData\\Roaming\\Autodesk\\Revit\\Addins\\2024\\RevitAutomationTables",
        };

        var loadedFiles = new HashSet<FileInfo>();
        var allFiles = new DirectoryInfo(assemblyFolder)
            .GetFiles("*.dll")
            .ToHashSet();
        var newFiles = allFiles
            .Where(f =>
                AssemblyName.GetAssemblyName(f.FullName) is { } fileName
                && _assemblies.Where(a => a.Name == fileName.Name).OrderBy(a => a.Version) is { } sameAsmb
                && (sameAsmb.Count() == 0 || sameAsmb.Last().Version < fileName.Version))
            .ToHashSet();

        if (newFiles.Count > 0)
        {
            foreach (var file in allFiles)
            {
                if (LoadAssemblyFile(file, ref allFiles, ref newFiles, ref loadedFiles))
                {
                    @return = true;
                }
            }
        }

        return @return;
    }
    
    public static bool LoadAssemblyFile(FileInfo currentFile, 
        ref HashSet<FileInfo> allFiles,
        ref HashSet<FileInfo> newFiles, 
        ref HashSet<FileInfo> loadedFiles)
    {
        bool load = false;

        if (loadedFiles.Contains(currentFile)) return true;
        
        if (newFiles.Contains(currentFile)) load = true;

        var mdReader = new PEReader(File.OpenRead(currentFile.FullName)).GetMetadataReader();
        foreach (var handle in mdReader.AssemblyReferences)
        {
            var asmbRef = mdReader.GetAssemblyReference(handle);
            var asmbName = mdReader.GetString(asmbRef.Name);

            if (loadedFiles.FirstOrDefault(f => f.Name == $"{asmbName}.dll") is { } lFile)
            {
                if (newFiles.Contains(lFile)) load = true;
                continue;
            }

            foreach (var file in allFiles)
            {
                if (file.Name == $"{asmbName}.dll")
                {
                    if (LoadAssemblyFile(file, ref allFiles, ref newFiles, ref loadedFiles)) load = true;
                    break;
                }
            }
        }

        if (load)
        {
            try
            {
                Assembly.Load(File.ReadAllBytes(currentFile.FullName));
            }
            catch (Exception)
            {
            }
        }

        loadedFiles.Add(currentFile);

        return load;
    }
}
