using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Microsoft.Scripting.Hosting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace PyCharmConnector;

public static class Engine
{
    internal static string UserFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    internal static string RepoFolder = @$"{UserFolder}\OneDrive\repos";
    internal static string ScrpFolder = @$"{RepoFolder}\PyCharmConnector\Engine\Scripts";
    internal static string ProjFolder = @$"{RepoFolder}\PythonInsideRevit";
    internal static string[] SearchPaths = new string[]
    {
        @"C:\Program Files\IronPython 2.7\Lib",
        @$"{RepoFolder}\PyCharmConnector\Engine\Scripts",
        @$"{RepoFolder}\PyCharmConnector\Engine\pydevd-pycharm",
        @$"{RepoFolder}\PythonInsideRevit",
    };

    static ScriptEngine PythonEngine;
    static ScriptScope Scope;
    static UIApplication UIApplication;

    public static void ExecuteScript(string path)
    {
        var script = PythonEngine.CreateScriptSourceFromFile(path);
        script.Execute(Scope);
    }

    public static void ExecuteCompiledScript(string resourceName)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
        using var reader = new StreamReader(stream);
        var script = PythonEngine.CreateScriptSourceFromString(reader.ReadToEnd());
        script.Execute(Scope);
    }

    public static void CreateEngine(UIControlledApplication contrUIApp, UIApplication uiapp)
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
        Scope.SetVariable("__connector__", typeof(ConnectorApplication));
        Scope.SetVariable("__handle__", uiapp.MainWindowHandle);

        // Setup variables
        Scope.SetVariable("contr_uiapp", contrUIApp);
        Scope.SetVariable("contr_app", contrUIApp.ControlledApplication);
        Scope.SetVariable("uiapp", uiapp);
        Scope.SetVariable("app", uiapp.Application);
        
        // Add search paths
        PythonEngine.SetSearchPaths(SearchPaths);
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

    public static void PostCommand(RevitCommandId cmdId)
    {
        try
        {
            UIApplication.PostCommand(cmdId);
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            // throw;
        }
    }
    
    public static void Suspend()
    {
        SetupVariables();
        ExecuteScript(@$"{ProjFolder}\suspend.py");
        PostCommand(Commands.SuspendCommand.CommandId);
    }

    public static void Connect()
    {
        PostCommand(Commands.ConnectCommand.CommandId);
    }
    
    public static void Disconnect()
    {
        PostCommand(Commands.DisconnectCommand.CommandId);
    }
    
    public static void SuspendCommand()
    {
        ExecuteCompiledScript("PyCharmConnector.Scripts.suspend.py");
    }
    
    public static void ConnectCommand()
    {
        ExecuteCompiledScript("PyCharmConnector.Scripts.connect.py");
        
        // foreach (var file in new DirectoryInfo(@$"{UserFolder}\OneDrive\repos\RevitAPI\.cert\bin").GetFiles("*.dll"))
        // {
        //     // Engine.Runtime.LoadAssembly(Assembly.LoadFrom(file.FullName));
        //     Engine.Runtime.LoadAssembly(Assembly.Load(System.IO.File.ReadAllBytes(file.FullName)));
        // }
        
        SetupVariables();
        
        ExecuteScript(@$"{ProjFolder}\startup.py");
        
        // try
        // {
        //     ExecuteScript(@$"{ProjFolder}\startup.py");
        // }
        // catch (Exception e)
        // {
        //     Console.WriteLine(e);
        // }

        Scope.SetVariable("__ready__", true);
    }

    public static void TerminateCommand()
    {
        ExecuteScript(@$"{ProjFolder}\shutdown.py");
    }
}
