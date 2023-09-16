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
using IronPython.Runtime.Operations;

namespace PyCharmConnector;

public class Engine
{
    internal static string UserFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    internal static string RepoFolder = @$"{UserFolder}\OneDrive\repos";
    internal static string ProjFolder = @$"{RepoFolder}\PythonInsideRevit";
    internal static string[] SearchPaths = new string[]
    {
        @"C:\Program Files\IronPython 2.7\Lib",
        @$"{RepoFolder}\PyCharmConnector\pydevd-pycharm",
        @$"{RepoFolder}\PythonInsideRevit",
    };

    ScriptEngine PythonEngine;
    ScriptScope Scope;
    UIApplication UIApplication;

    public void ExecuteScript(string path)
    {
        var script = PythonEngine.CreateScriptSourceFromFile(path);
        
        try
        {
            script.Execute(Scope);
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
        }
    }

    public void ExecuteCompiledScript(string resourceName)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
        using var reader = new StreamReader(stream);
        var script = PythonEngine.CreateScriptSourceFromString(reader.ReadToEnd());
        script.Execute(Scope);
    }

    public Engine(UIControlledApplication contrUIApp, UIApplication uiapp, PortMonitor monitor)
    {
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
        Scope.SetVariable("__engine__", this);

        // Setup variables
        Scope.SetVariable("contr_uiapp", contrUIApp);
        Scope.SetVariable("contr_app", contrUIApp.ControlledApplication);
        Scope.SetVariable("uiapp", uiapp);
        Scope.SetVariable("app", uiapp.Application);
        
        // Add search paths
        PythonEngine.SetSearchPaths(SearchPaths);
    }

    public void SetupVariables()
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
    
    public void SuspendCommand()
    {
        SetupVariables();
        ExecuteScript(@$"{ProjFolder}\suspend.py");
    }
    
    public void ConnectCommand()
    {
        ExecuteCompiledScript("PyCharmConnector.Scripts.connect.py");
        
        // foreach (var file in new DirectoryInfo(@$"{UserFolder}\OneDrive\repos\RevitAPI\.cert\bin").GetFiles("*.dll"))
        // {
        //     // Engine.Runtime.LoadAssembly(Assembly.LoadFrom(file.FullName));
        //     Engine.Runtime.LoadAssembly(Assembly.Load(System.IO.File.ReadAllBytes(file.FullName)));
        // }
        
        SetupVariables();
        ExecuteScript(@$"{ProjFolder}\startup.py");
        
        // var script = PythonEngine.CreateScriptSourceFromString(
        //     $"# coding=utf-8\n\nimport traceback\n\ntry:\n    import main\n    {File.ReadAllText(@$"{ProjFolder}\startup.py")}\n    print(\"Startup complete!\")\n    main.__ready__ = True\nexcept:\n    traceback.print_exc()");
        // script.Execute(Scope);

        Scope.SetVariable("__ready__", true);
    }

    public void TerminateCommand()
    {
        // Implement command: when an exception is thrown while shutting down, the engine is not
        // diposed and the script will be executed upon the next startup to make is possible to
        // debug the failures
        
        ExecuteScript(@$"{ProjFolder}\shutdown.py");
    }
    
    // TODO: Try Engine in a different thread
}
