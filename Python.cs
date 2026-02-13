using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.Collections.Generic;
using System.IO;

namespace PyCharmConnector;

public static class Python
{
    private static IntPtr _threadPointer;

    internal static dynamic sys;
    internal static dynamic builtins;
    internal static dynamic inspect;
    internal static dynamic main;

    internal static Dictionary<string, dynamic> FixtureValues = new();

    public static void Setup()
    {
        Environment.SetEnvironmentVariable(
            "PYTHONHOME",
            Paths.PathToPython,
            EnvironmentVariableTarget.Process);

        Environment.SetEnvironmentVariable(
            "PYTHONPATH", 
            $"{Paths.PathToPython};{Path.Combine(Paths.PathToPython, "Lib")};{Path.Combine(Paths.PathToPython, "DLLs")}",
            EnvironmentVariableTarget.Process);
        
        Runtime.PythonDLL = @$"{Paths.PathToPython}\{Paths.PythonVersion}.dll";
        PythonEngine.Initialize();
        _threadPointer = PythonEngine.BeginAllowThreads();

        using (Py.GIL())
        {
            sys = Py.Import("sys");
            builtins = Py.Import("builtins");
            inspect = Py.Import("inspect");
            main = Py.Import("main");
        }
    }

    public static dynamic SetupVariables(UIApplication app)
    {
        sys.path.append(Paths.PathToLib);
        sys.path.append(Paths.PathToPydevd);
        sys.path.append(Paths.PathToHelpers);

        dynamic main = Py.Import("main");

        main.__builtins__.__setitem__("__revit__", app);
        main.__builtins__.__setitem__("uidoc", app?.ActiveUIDocument);
        main.__builtins__.__setitem__("doc", app?.ActiveUIDocument?.Document);
        main.__builtins__.__setitem__("selection", new PyList());
        if (app?.ActiveUIDocument is { } uidoc
           && uidoc.Document is { IsValidObject: true} doc 
           && uidoc.Selection?.GetElementIds() is { Count: > 0 } ids)
            foreach (var id in ids)
                main.__builtins__["selection"].append(doc.GetElement(id));

        return sys;
    }

    public static void Dispose()
    {
        PythonEngine.EndAllowThreads(_threadPointer);
        PythonEngine.Shutdown();
    }

    internal static string FindProjectRoot(string startDirectory)
    {
        if (string.IsNullOrEmpty(startDirectory))
            return null;

        string cur = startDirectory;
        while (!string.IsNullOrEmpty(cur))
        {
            if (Directory.Exists(Path.Combine(cur, ".idea"))
                || Directory.Exists(Path.Combine(cur, ".git")))
            {
                try
                {
                    return Path.GetFullPath(cur);
                }
                catch
                {
                    return cur;
                }
            }

            string parent = Path.GetDirectoryName(cur);
            if (string.IsNullOrEmpty(parent) || string.Equals(parent, cur, StringComparison.OrdinalIgnoreCase))
                break;
            cur = parent;
        }

        return null;
    }

    internal static string GetModuleName(string filename, out string projectRoot)
    {
        projectRoot = null;

        if (string.IsNullOrEmpty(filename))
            return string.Empty;

        string fileFullPath;
        try
        {
            fileFullPath = Path.GetFullPath(filename);
        }
        catch
        {
            return string.Empty;
        }

        string fileDir = Path.GetDirectoryName(fileFullPath);
        if (string.IsNullOrEmpty(fileDir))
            return null;

        // Find project root by delegating to helper
        projectRoot = FindProjectRoot(fileDir);

        // Walk upwards from the file's directory, collecting package folder names that contain __init__.
        var packageParts = new List<string>();
        string current = fileDir;
        while (!string.IsNullOrEmpty(current))
        {
            // If we've found a project root and we've reached it, stop searching (do not include the project root itself)
            if (!string.IsNullOrEmpty(projectRoot))
            {
                try
                {
                    string normalizedCurrent = Path.GetFullPath(current).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    string normalizedRoot = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (string.Equals(normalizedCurrent, normalizedRoot, StringComparison.OrdinalIgnoreCase))
                        break;
                }
                catch
                {
                    // ignore and continue
                }
            }

            if (File.Exists(Path.Combine(current, "__init__.py")))
            {
                packageParts.Add(Path.GetFileName(current));
            }

            string parent = Path.GetDirectoryName(current);
            if (string.IsNullOrEmpty(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
                break;
            current = parent;
        }

        packageParts.Reverse();

        var moduleParts = new List<string>(packageParts);
        moduleParts.Add(Path.GetFileNameWithoutExtension(fileFullPath));

        string moduleName = string.Join(".", moduleParts).Trim('.');
        return moduleName;
    }
}
