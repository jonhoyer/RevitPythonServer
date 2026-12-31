#if NET8_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

namespace RevitPythonServer;

/// <summary>
/// Isolated .NET 8 <see cref="AssemblyLoadContext"/> for Revit 2025–2027 that loads
/// <c>Python.Runtime.dll</c> (<c>pythonnet</c>) and <c>RevitPythonServer</c>'s Python runtime host
/// in an independent context—preventing assembly collisions with Dynamo or pyRevit while sharing
/// Revit API and BCL types from <see cref="AssemblyLoadContext.Default"/>.
/// </summary>
internal sealed class PluginLoadContext : AssemblyLoadContext
{
    private static readonly HashSet<string> SharedHostAssemblies = new(StringComparer.OrdinalIgnoreCase)
    {
        "RevitAPI",
        "RevitAPIUI",
        "AdWindows",
        "UIFramework",
        "UIFrameworkServices",
    };

    private readonly string _pluginDirectory;

    public PluginLoadContext(string pluginDirectory)
        : base("RevitPythonServerIsolatedContext", isCollectible: false)
    {
        _pluginDirectory = pluginDirectory;
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        string? simpleName = assemblyName.Name;
        if (string.IsNullOrEmpty(simpleName))
        {
            return null;
        }

        if (SharedHostAssemblies.Contains(simpleName))
        {
            foreach (var loaded in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (string.Equals(loaded.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase))
                {
                    return loaded;
                }
            }

            return null;
        }

        string candidatePath = Path.Combine(_pluginDirectory, simpleName + ".dll");
        if (File.Exists(candidatePath))
        {
            return LoadFromAssemblyPath(candidatePath);
        }

        return null;
    }

    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
    {
        string fileName = unmanagedDllName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
            ? unmanagedDllName
            : unmanagedDllName + ".dll";

        string pythonCandidate = Path.Combine(_pluginDirectory, "python", fileName);
        if (File.Exists(pythonCandidate))
        {
            return LoadUnmanagedDllFromPath(pythonCandidate);
        }

        string rootCandidate = Path.Combine(_pluginDirectory, fileName);
        if (File.Exists(rootCandidate))
        {
            return LoadUnmanagedDllFromPath(rootCandidate);
        }

        return IntPtr.Zero;
    }
}
#endif
