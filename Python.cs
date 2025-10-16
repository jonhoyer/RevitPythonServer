using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Python.Runtime;

namespace PyCharmConnector;

public class Python
{
    public static readonly string PathToProject = @$"C:\Users\hoyer\source\repos\fireschnupfen\PythonProject";
    public static readonly string PathToVenv = @$"{PathToProject}\venv\Lib\site-packages";

    private static readonly string UserFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static readonly string PathToScripts = @$"C:\Users\hoyer\source\repos\fireschnupfen\PyCharmConnector\Scripts";
    private static readonly string PathToPydevd = @$"C:\Program Files\JetBrains\PyCharm 2024.3.6\debug-eggs\pydevd-pycharm";
    private static readonly string PathToPython = @$"{UserFolder}\AppData\Local\Programs\Python\python-3.11.6-embed-amd64";

    public static string SuspendFileFolder = @"C:\Users\hoyer\source\repos\fireschnupfen\PyCharmConnector\Scripts\";
    public static string SuspendFilePath = @"C:\Users\hoyer\source\repos\fireschnupfen\PyCharmConnector\Scripts\suspend.py";

    public ExternalEvent ConnectExternalEvent;
    public ExternalEvent SuspendExternalEvent;
    public ExternalEvent RunScriptExternalEvent;
    public ExternalEvent TerminateExternalEvent;

    private static IntPtr _threadPointer;
    public static int PortNumber;

    private dynamic sys;
    private dynamic pydevd;

    public HashSet<FileInfo> NewFiles = new();
    public string AssembliesDirectoryPath
    {
        get => DllFileChangeMonitor.DirectoryPath;
        set => DllFileChangeMonitor.DirectoryPath = value;
    }

    // New poll external event that will be raised from a background thread.
    public ExternalEvent PollExternalEvent;
    // Poll thread / cancellation
    private Thread? _pollThread;
    private CancellationTokenSource? _pollCancellation;
    private const int PollIntervalMs = 100; // adjust as needed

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

        Runtime.PythonDLL = @$"{PathToPython}\python311.dll";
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

    /// <summary>
    /// Called from the background ExternalEvent handler (on the Revit/main thread) each time the external event is raised.
    /// Put actions here that must run on the Revit API thread or need the Python GIL.
    /// </summary>
    public void OnExternalEventTick(UIApplication app)
    {
        if (NewFiles is { Count: > 0 })
        {
            UpdateAssemblies();

            PythonEngine.ShutdownLight();
            PythonEngine.InitializeLight();
        }

        NewFiles = new();

        using (Py.GIL())
        {
            try
            {
                // dynamic runpy = Py.Import("runpy");
                // runpy.run_path("C:\\Users\\hoyer\\source\\repos\\fireschnupfen\\PyCharmConnector\\Scripts\\suspend.py", run_name: "__main__");

                dynamic myModule = Py.Import("main");
                PyObject localDict = myModule.GetAttr("__dict__");
                PythonEngine.Exec("pass", null, localDict);
            }
            catch (Exception)
            {
            }
        }
    }

    public void StartPollThread()
    {
        if (_pollThread != null && _pollThread.IsAlive)
            return;

        _pollCancellation = new CancellationTokenSource();
        var token = _pollCancellation.Token;

        _pollThread = new Thread(() =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    PollExternalEvent?.Raise();
                }
                catch
                {
                    // swallow any exceptions thrown when raising the event
                }

                try
                {
                    Thread.Sleep(PollIntervalMs);
                }
                catch (ThreadInterruptedException)
                {
                    break;
                }
            }
        })
        {
            IsBackground = true,
            Name = "PyCharmConnector.PollThread"
        };

        _pollThread.Start();
    }

    public void StopPollThread()
    {
        try
        {
            _pollCancellation?.Cancel();

            if (_pollThread != null && _pollThread.IsAlive)
            {
                // Give the thread a brief moment to finish cleanly
                if (!_pollThread.Join(500))
                {
                    try { _pollThread.Interrupt(); } catch { }
                }
            }
        }
        catch
        {
            // ignore stop errors
        }
        finally
        {
            _pollThread = null;
            _pollCancellation?.Dispose();
            _pollCancellation = null;
        }
    }

    public void Dispose()
    {
        PythonEngine.EndAllowThreads(_threadPointer);
        PythonEngine.Shutdown();
    }

    public bool UpdateAssemblies()
    {
        bool @return = false;

        var loadedFiles = new HashSet<FileInfo>();

        var allFiles = new DirectoryInfo(AssembliesDirectoryPath).GetFiles("*.dll").ToHashSet();

        if (NewFiles.Count > 0)
            foreach (var file in allFiles)
                if (LoadAssemblyFile(file, ref allFiles, ref NewFiles, ref loadedFiles))
                    @return = true;

        return @return;
    }

    public bool LoadAssemblyFile(FileInfo currentFile,
        ref HashSet<FileInfo> allFiles,
        ref HashSet<FileInfo> newFiles,
        ref HashSet<FileInfo> loadedFiles)
    {
        bool load = false;

        if (loadedFiles.Contains(currentFile)) 
            return true;

        if (newFiles.Contains(currentFile)) 
            load = true;

        var assembly = Assembly.Load(File.ReadAllBytes(currentFile.FullName));
        foreach (var asmbName in assembly.GetReferencedAssemblies())
        {
            var dllName = $"{asmbName.Name}.dll";
            if (loadedFiles.FirstOrDefault(f => f.Name == dllName) is { } lFile)
            {
                if (newFiles.Contains(lFile)) 
                    load = true;
                continue;
            }

            foreach (var file in allFiles)
            {
                if (file.Name == dllName)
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

            using (Py.GIL())
            {
                dynamic sys = Py.Import("sys");
                var keys = sys.modules.keys();
                foreach (PyObject key in keys)
                {
                    dynamic module = sys.modules.get(key);

                    if (module == null)
                        continue;

                    if (module.__dict__.__contains__("__file__")
                        && module.__file__ == currentFile.Name)
                    {
                        sys.modules.pop(key);
                        break;
                    }
                }
            }
        }

        loadedFiles.Add(currentFile);

        return load;
    }
}
