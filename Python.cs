using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.Collections.Generic;
using System.IO;

namespace RevitPythonServer;

public static class Python
{
    private static IntPtr _threadPointer;

    public static void Setup(PythonEnvironment environment)
    {
        Runtime.PythonDLL = environment.PythonDll;

        Environment.SetEnvironmentVariable("PYTHONHOME", environment.PythonHome);
        Environment.SetEnvironmentVariable("PYTHONPATH", null);

        PythonEngine.Initialize();
        _threadPointer = PythonEngine.BeginAllowThreads();

        using (Py.GIL())
        {
            dynamic site = Py.Import("site");
            string sitePackages = Path.Combine(environment.PythonHome, "Lib", "site-packages");
            site.addsitedir(sitePackages);
        }
    }

    public static void Dispose()
    {
        try
        {
            PythonEngine.EndAllowThreads(_threadPointer);
            PythonEngine.Shutdown();
        }
        catch (Exception ex)
        {
            Logger.Error("Error disposing Python engine.", ex);
        }
    }
}
