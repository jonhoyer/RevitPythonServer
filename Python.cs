using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Python.Runtime;

namespace PyCharmConnector;

public class Python
{
    public static readonly string PathToProject = @$"C:\Users\hoyer\source\repos\fireschnupfen\PythonProject1";
    public static readonly string PathToVenv = @$"{PathToProject}\venv\Lib\site-packages";

    private static readonly string UserFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static readonly string PathToScripts = @$"C:\Users\hoyer\source\repos\fireschnupfen\PyCharmConnector\Scripts";
    private static readonly string PathToPydevd = @$"C:\Program Files\JetBrains\PyCharm 2024.3.6\debug-eggs\pydevd-pycharm";
    private static readonly string PathToPython = @$"{UserFolder}\AppData\Local\Programs\Python\Python312";

    public static string SuspendFileFolder = @"C:\Users\hoyer\source\repos\fireschnupfen\PyCharmConnector\Scripts\";
    public static string SuspendFilePath = @"C:\Users\hoyer\source\repos\fireschnupfen\PyCharmConnector\Scripts\suspend.py";

    public ExternalEvent ConnectExternalEvent;
    public ExternalEvent SuspendExternalEvent;
    public ExternalEvent RunScriptExternalEvent;
    public ExternalEvent TerminateExternalEvent;
    
    private static IntPtr _threadPointer;
    public static int PortNumber;

    public static string RunScriptPath = "";

    private dynamic sys;
    private dynamic pydevd;

    public Python(string version)
    {
        Environment.SetEnvironmentVariable(
            "PYTHONHOME", 
            PathToPython, 
            EnvironmentVariableTarget.Process);

        Environment.SetEnvironmentVariable(
            "PYTHONPATH", 
            $"{PathToPython};{Path.Combine(PathToPython, "Lib")};{Path.Combine(PathToPython, "DLLs")}",
            EnvironmentVariableTarget.Process);
        
        // UpdateAssemblies(version);

        Runtime.PythonDLL = @$"{PathToPython}\python312.dll";
        PythonEngine.Initialize();
        _threadPointer = PythonEngine.BeginAllowThreads();
            
        using (Py.GIL())
        {
            sys = Py.Import("sys");
            sys.path.append(PathToScripts);
            sys.path.append(PathToProject);
            sys.path.append(PathToPydevd);
            sys.path.append(PathToVenv);
            pydevd = Py.Import("pydevd_pycharm");
        }
    }

    public void Dispose()
    {
        PythonEngine.EndAllowThreads(_threadPointer);
        PythonEngine.Shutdown();
    }

    public void OnIdling(object sender, IdlingEventArgs e)
    {
        using (Py.GIL())
        {
            try
            {
                dynamic myModule = Py.Import("main");
                PyObject localDict = myModule.GetAttr("__dict__");
                PythonEngine.Exec("pass", null, localDict);

                // dynamic runpy = Py.Import("runpy");
                // runpy.run_path(SuspendFilePath, run_name: "__main__");

                // Py.Import("suspend");
                // if (sys.modules.HasKey("suspend"))
                //     sys.modules.__delitem__("suspend");

            }
            catch (Exception)
            {
            }
        }
    }

    private static List<AssemblyName> _assemblies = new();

    public static bool UpdateAssemblies(string version)
    {

        _assemblies = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName()).ToList();
        
        bool @return = false;

        var assemblyFolder = version switch
        {
            "2022" => "C:\\Users\\hoyer\\AppData\\Roaming\\Autodesk\\Revit\\Addins\\2022",
            "2023" => "C:\\Users\\hoyer\\AppData\\Roaming\\Autodesk\\Revit\\Addins\\2023",
            "2024" => "C:\\Users\\hoyer\\AppData\\Roaming\\Autodesk\\Revit\\Addins\\2024",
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
