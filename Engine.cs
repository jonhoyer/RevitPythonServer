using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Microsoft.Scripting.Hosting;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using IronPython.Modules;
using IronPython.Runtime.Operations;

namespace PyCharmConnector;

public static class Engine
{
    static bool Initialized = false;
    
    static string UserFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static string RepoFolder = @$"{UserFolder}\OneDrive\repos";
    static string ProjFolder = @$"{RepoFolder}\PythonInsideRevit";

    static ScriptEngine PythonEngine;
    static ScriptScope Scope;
    static UIApplication UIApplication;

    private static Dictionary<string, DateTime> Assemblies;
    
    public static void ExecuteScript(string path)
    {
        try
        {
            PythonEngine.CreateScriptSourceFromFile(path).Execute(Scope);
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
        }
    }

    public static void ExecuteCompiledScript(string resourceName)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
        using var reader = new StreamReader(stream);
        var script = PythonEngine.CreateScriptSourceFromString(reader.ReadToEnd());
        script.Execute(Scope);
    }

    public static void TryInitializeEngine(UIControlledApplication contrUIApp, UIApplication uiapp, PortMonitor monitor)
    {
        if (Initialized && PythonEngine != null)
        {
            return;
        }

        Assemblies = new();
        UIApplication = uiapp;

        // create engine
        PythonEngine = IronPython.Hosting.Python.CreateEngine(
            new Dictionary<string, object>()
            {
                { "Frames", true },
                { "FullFrames", true }
            });

        // Load assemblies for python engine
        PythonEngine.Runtime.LoadAssembly(typeof(Document).Assembly);
        PythonEngine.Runtime.LoadAssembly(typeof(UIDocument).Assembly);
        PythonEngine.Runtime.LoadAssembly(typeof(Engine).Assembly);
        PythonEngine.Runtime.LoadAssembly(typeof(ConnectorApplication).Assembly);

        Scope = IronPython.Hosting.Python.CreateModule(PythonEngine, "main");
        
        // Setup internal variables for processing
        Scope.SetVariable("__ready__", false);
        Scope.SetVariable("__monitor__", monitor);
        Scope.SetVariable("__handle__", uiapp.MainWindowHandle);

        // Setup variables
        Scope.SetVariable("contr_uiapp", contrUIApp);
        Scope.SetVariable("contr_app", contrUIApp.ControlledApplication);
        Scope.SetVariable("uiapp", uiapp);
        Scope.SetVariable("app", uiapp.Application);
        
        // Add search paths
        PythonEngine.SetSearchPaths(new []
        {
            @"C:\Program Files\IronPython 2.7\Lib",
            @$"{RepoFolder}\PyCharmConnector\pydevd-pycharm",
            @$"{RepoFolder}\PythonInsideRevit",
        });
    }

    public static void PostMessage(string msg)
    {
        var script = PythonEngine.CreateScriptSourceFromString($"import sys\nsys.stderr.write(\"{msg}\")");
        script.Execute(Scope);
    }

    public static void SetupVariables()
    {
        var uidoc = UIApplication.ActiveUIDocument;
        if (uidoc != null)
        {
            var doc = uidoc.Document;
            Scope.SetVariable("uidoc", uidoc);
            Scope.SetVariable("doc", doc);
            Scope.SetVariable("view", doc.ActiveView);
            Scope.SetVariable("trans", new Transaction(doc, "PyCharm Transaction"));
            Scope.SetVariable("selection", uidoc.Selection.GetElementIds().Select(x => doc.GetElement(x)).ToList());
        }
        Scope.SetVariable("addin", UIApplication.ActiveAddInId);
    }
    
    public static void SuspendCommand()
    {
        LoadAssemblies();
        SetupVariables();
        ExecuteScript(@$"{ProjFolder}\suspend.py");
    }
    
    public static void ConnectCommand()
    {
        ExecuteCompiledScript("PyCharmConnector.Scripts.connect.py");

        LoadAssemblies();
        foreach (var file in new DirectoryInfo(@$"{UserFolder}\OneDrive\repos\RevitAPI\.cert\bin").GetFiles("*.dll"))
        {
            PythonEngine.Runtime.LoadAssembly(Assembly.Load(System.IO.File.ReadAllBytes(file.FullName)));
        }
        
        if (!Initialized)
        {
            SetupVariables();
            ExecuteScript(@$"{ProjFolder}\startup.py");
            Initialized = true;
        }
        else
        {
            PostMessage("The Engine didnt terminate gracefully!");            
            ExecuteScript(@$"{ProjFolder}\shutdown.py");
        }
        
        Scope.SetVariable("__ready__", true);
    }

    public static void TerminateCommand()
    {
        // Implement command: when an exception is thrown while shutting down, the engine is not
        // diposed and the script will be executed upon the next startup to make is possible to
        // debug the failures
        
        ExecuteCompiledScript("PyCharmConnector.Scripts.terminate.py");
        try
        {
            PythonEngine.CreateScriptSourceFromFile(@$"{ProjFolder}\shutdown.py").Execute(Scope);
            Initialized = false;
            PythonEngine = null;
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
        }
    }

    public static void LoadAssemblies()
    {
        // Debug 
        return;
        
        foreach (var file in new DirectoryInfo(@$"{UserFolder}\OneDrive\repos\RevitAPI\.cert\bin").GetFiles("*.dll"))
        {
            if (file.Name != "PyCharmConnector.dll")
            {
                if (!Assemblies.ContainsKey(file.FullName) || !(file.LastWriteTime == Assemblies[file.FullName]))
                {
                    PythonEngine.Runtime.LoadAssembly(Assembly.Load(System.IO.File.ReadAllBytes(file.FullName)));
                    Assemblies[file.FullName] = file.LastWriteTime;
                }
            }
        }
    }
    
    // TODO: Try Engine in a different thread
}
