using Python.Runtime;
using System;
using System.IO;

namespace RevitPythonServer;

public static class Python
{
    private static IntPtr _threadPointer;
    private static bool _isInitialized;

    public static bool IsInitialized => _isInitialized;

    public static void Setup(PythonEnvironment environment)
    {
        if (_isInitialized)
            return;

        Runtime.PythonDLL = environment.PythonDll;
        RuntimeData.FormatterType = typeof(NoopFormatter);

        var prevPythonHome = Environment.GetEnvironmentVariable("PYTHONHOME");
        var prevPythonPath = Environment.GetEnvironmentVariable("PYTHONPATH");
        try
        {
            Environment.SetEnvironmentVariable("PYTHONHOME", environment.PythonHome);
            Environment.SetEnvironmentVariable("PYTHONPATH", null);

            PythonEngine.Initialize();
        }
        finally
        {
            Environment.SetEnvironmentVariable("PYTHONHOME", prevPythonHome);
            Environment.SetEnvironmentVariable("PYTHONPATH", prevPythonPath);
        }

        _threadPointer = PythonEngine.BeginAllowThreads();
        _isInitialized = true;

        using (Py.GIL())
        {
            dynamic os = Py.Import("os");
            if (prevPythonHome == null)
            {
                if ((bool)os.environ.__contains__("PYTHONHOME"))
                {
                    os.environ.pop("PYTHONHOME");
                }
            }
            else
            {
                os.environ["PYTHONHOME"] = prevPythonHome;
            }

            if (prevPythonPath == null)
            {
                if ((bool)os.environ.__contains__("PYTHONPATH"))
                {
                    os.environ.pop("PYTHONPATH");
                }
            }
            else
            {
                os.environ["PYTHONPATH"] = prevPythonPath;
            }

            dynamic site = Py.Import("site");
            string sitePackages = Path.Combine(environment.PythonHome, "Lib", "site-packages");
            if (Directory.Exists(sitePackages))
            {
                site.addsitedir(sitePackages);
            }

            dynamic clr = Py.Import("clr");
            clr.AddReference("RevitAPI");
            clr.AddReference("RevitAPIUI");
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
