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
    private static bool _isInitialized;

    public static void Setup(PythonEnvironment environment)
    {
        Runtime.PythonDLL = environment.PythonDll;

        Environment.SetEnvironmentVariable("PYTHONHOME", environment.PythonHome);
        Environment.SetEnvironmentVariable("PYTHONPATH", null);

        PythonEngine.Initialize();
        _threadPointer = PythonEngine.BeginAllowThreads();
        _isInitialized = true;

        using (Py.GIL())
        {
            dynamic site = Py.Import("site");
            string sitePackages = Path.Combine(environment.PythonHome, "Lib", "site-packages");
            site.addsitedir(sitePackages);
        }
    }

    public static void Dispose()
    {
        if (!_isInitialized)
            return;

        try
        {
            PythonEngine.EndAllowThreads(_threadPointer);
            PythonEngine.Shutdown();
        }
        catch (Exception ex)
        {
            Logger.Error("Error disposing Python engine.", ex);
        }
        finally
        {
            _threadPointer = IntPtr.Zero;
            _isInitialized = false;
        }
    }
}
