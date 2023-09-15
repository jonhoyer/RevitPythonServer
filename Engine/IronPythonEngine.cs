using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Microsoft.Scripting.Hosting;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Engine.Commands;

namespace Engine;

public static class IronPythonEngine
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

    internal static bool Suspended;
    
    internal static bool Connected;
    
    static ScriptEngine Engine;
    static ScriptScope Scope;
    static UIApplication UIApplication;

    public static void ExecuteScript(string path)
    {
        var script = Engine.CreateScriptSourceFromFile(path);
        script.Execute(Scope);
    }

    public static void ExecuteCompiledScript(string resourceName)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
        using var reader = new StreamReader(stream);
        var script = Engine.CreateScriptSourceFromString(reader.ReadToEnd());
        script.Execute(Scope);
    }

    public static void CreateEngine(UIControlledApplication contrUIApp, UIApplication uiapp)
    {
        UIApplication = uiapp;

        // create engine
        Engine = IronPython.Hosting.Python.CreateEngine(
            new Dictionary<string, object>()
            {
                { "Frames", true },
                { "FullFrames", true }
            });

        // Load assemblies for python engine
        Engine.Runtime.LoadAssembly(typeof(Document).Assembly);
        Engine.Runtime.LoadAssembly(typeof(UIDocument).Assembly);
        Engine.Runtime.LoadAssembly(Assembly.LoadFrom(@$"{RepoFolder}\RevitAPI\.cert\bin\PyCharmConnector.dll"));

        // Add search paths
        Engine.SetSearchPaths(SearchPaths);

        // Setup variables
        Scope = IronPython.Hosting.Python.CreateModule(Engine, "main");
        Scope.SetVariable("window_handle", uiapp.MainWindowHandle);
        Scope.SetVariable("contr_uiapp", contrUIApp);
        Scope.SetVariable("contr_app", contrUIApp.ControlledApplication);
        Scope.SetVariable("uiapp", uiapp);
        Scope.SetVariable("app", uiapp.Application);
        
        Scope.SetVariable("__ready__", false);
    }

    public static void PostCommand(RevitCommandId cmdId)
    {
        try
        {
            UIApplication.PostCommand(cmdId);
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
        }
    }

    public static void SetExtendedVariables()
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
    
    public static void Suspend()
    {
        SetExtendedVariables();
        ExecuteScript(@$"{ProjFolder}\suspend.py");
        try
        {
            UIApplication.PostCommand(SuspendCommand.CommandId);
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
        }
    }
    
    public static void Continue()
    {
    }

    public static void Connect()
    {
        PostCommand(ConnectCommand.CommandId);
    }
    
    public static void ConnectMethod()
    {
        ExecuteCompiledScript("Engine.Scripts.connect.py");
        
        foreach (var file in new DirectoryInfo(@$"{UserFolder}\OneDrive\repos\RevitAPI\.cert\bin").GetFiles("*.dll"))
        {
            // Engine.Runtime.LoadAssembly(Assembly.LoadFrom(file.FullName));
            Engine.Runtime.LoadAssembly(Assembly.Load(System.IO.File.ReadAllBytes(file.FullName)));
        }
        
        SetExtendedVariables();
        
        try
        {
            ExecuteScript(@$"{ProjFolder}\startup.py");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
        }

        Scope.SetVariable("__ready__", true);
    }

    public static void DisconnectMethod()
    {
        try
        {
            ExecuteScript(@$"{ProjFolder}\shutdown.py");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
        }
        
        Connected = false;
    }
}
