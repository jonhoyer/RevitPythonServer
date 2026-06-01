using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.Collections.Generic;
using System.IO;

namespace PyCharmConnector;

public static class Python
{
    private static IntPtr _threadPointer;

    public static void Setup(FileInfo python)
    {
        var venvPath = python.Directory.Parent.FullName;
        var pythonDll = python.FullName;

        Runtime.PythonDLL = pythonDll;

        Environment.SetEnvironmentVariable("PYTHONHOME", venvPath);
        Environment.SetEnvironmentVariable("PYTHONPATH", null);

        PythonEngine.Initialize();
        _threadPointer = PythonEngine.BeginAllowThreads();

        using (Py.GIL())
        {
            dynamic site = Py.Import("site");
            string sitePackages = Path.Combine(venvPath, "Lib", "site-packages");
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
        catch
        {
        }
    }

    public static void SetupUIApp(UIApplication app)
    {
        dynamic module = Py.Import("remote_execution_bridge");
        module.__builtins__.__setitem__("__revit__", app);
    }

    public static void SetupView(View activeView)
    {
        dynamic module = Py.Import("remote_execution_bridge");
        module.__builtins__.__setitem__("view", activeView);
        module.__builtins__.__setitem__("doc", activeView?.Document);
        module.__builtins__.__setitem__("uidoc", new UIDocument(activeView?.Document));
    }

    public static void SetupSelection(Document doc, ISet<ElementId> selectedIds)
    {
        dynamic module = Py.Import("remote_execution_bridge");
        module.__builtins__.__setitem__("selection", new PyList());
        foreach (var id in selectedIds)
            module.__builtins__["selection"].append(doc.GetElement(id));
    }

    /*internal static string FindProjectRoot(string startDirectory)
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
    }*/

    /*internal static string GetModuleName(string filename, out string projectRoot)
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
    }*/
}
