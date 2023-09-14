using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Microsoft.Scripting.Hosting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Engine;

public static class IronPythonEngine
{
    static string UserFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static string RepoFolder = @$"{UserFolder}\OneDrive\repos";
    static string ProjFolder = @$"{RepoFolder}\PythonInsideRevit";
    static string[] SearchPaths = new string[]
    {
        @"C:\Program Files\IronPython 2.7\Lib",
        @$"{Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)}\OneDrive\repos\PyCharmConnector\Engine\Scripts",
        @$"{Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)}\OneDrive\repos\PyCharmConnector\Engine\pydevd-pycharm",
        @$"{Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)}\OneDrive\repos\PythonInsideRevit",
    };

    static ScriptEngine Engine;
    public static ScriptScope Scope;
    public static UIApplication UIApplication;

    private static void ExecuteScript(string path)
    {
        var script = Engine.CreateScriptSourceFromFile(path);
        script.Execute(Scope);
    }

    private static void ExecuteCompiledScript(string resourceName)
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
    }

    public static void PostCommand(RevitCommandId cmdId)
    {
        try
        {
            UIApplication.PostCommand(cmdId);
        }
        catch
        {
            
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
        ExecuteScript(@$"{RepoFolder}\PyCharmConnector\Engine\Scripts\suspend.py");
    }

    public static void Connect()
    {
        ExecuteCompiledScript("Engine.Scripts.connect.py");
        foreach (var file in new DirectoryInfo(@$"{UserFolder}\OneDrive\repos\RevitAPI\.cert\bin").GetFiles("*.dll"))
        {
            // Engine.Runtime.LoadAssembly(Assembly.LoadFrom(file.FullName));
            Engine.Runtime.LoadAssembly(Assembly.Load(System.IO.File.ReadAllBytes(file.FullName)));
        }
        SetExtendedVariables();
        ExecuteScript(@$"{ProjFolder}\startup.py");
    }

    public static void Disconnect()
    {
        ExecuteScript(@$"{ProjFolder}\shutdown.py");
    }
}
