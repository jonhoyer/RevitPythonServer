using System;
using System.IO;
using System.Text.RegularExpressions;

namespace PyCharmConnector;

internal static class Settings
{
    private const int DefaultDebugPort = 9001;
    private const int DefaultExecutePort = 9002;
    private const int DefaultTestPort = 9003;
    private const string DefaultHost = "127.0.0.1";
    private const string DefaultAssemblyPath = "";
    private const string FileName = "pycharmconnector.json";

    public static int DebugPort { get; private set; } = DefaultDebugPort;
    public static int ExecutePort { get; private set; } = DefaultExecutePort;
    public static int TestPort { get; private set; } = DefaultTestPort;
    public static string Host { get; private set; } = DefaultHost;
    public static string AssemblyPath { get; private set; } = DefaultAssemblyPath;

    public static void Load()
    {
        try
        {
            var folder = Path.GetDirectoryName(typeof(Settings).Assembly.Location) ?? AppDomain.CurrentDomain.BaseDirectory;
            var path = Path.Combine(folder, FileName);

            if (!File.Exists(path))
            {
                // create a helpful default file for end users
                var defaultJson = "{\n  \"host\": \"" + DefaultHost + "\",\n  \"debugPort\": " + DefaultDebugPort + ",\n  \"executePort\": " + DefaultExecutePort + ",\n  \"assemblyPath\": \"" + DefaultAssemblyPath + "\"\n}\n";
                try
                {
                    File.WriteAllText(path, defaultJson);
                }
                catch
                {
                    // ignore write failures (e.g., protected location). We'll just use defaults.
                }

                DebugPort = DefaultDebugPort;
                ExecutePort = DefaultExecutePort;
                AssemblyPath = DefaultAssemblyPath;
                return;
            }

            var text = File.ReadAllText(path);

            Host = ParseString(text, "host") ?? ParseString(text, "debugHost") ?? DefaultHost;
            DebugPort = ParsePort(text, "debugPort") ?? DefaultDebugPort;
            ExecutePort = ParsePort(text, "executePort") ?? DefaultExecutePort;
            TestPort = ParsePort(text, "testPort") ?? DefaultTestPort;
            AssemblyPath = ParseString(text, "assemblyPath") ?? DefaultAssemblyPath;
        }
        catch
        {
            DebugPort = DefaultDebugPort;
            ExecutePort = DefaultExecutePort;
            AssemblyPath = DefaultAssemblyPath;
        }
    }

    private static int? ParsePort(string json, string key)
    {
        if (string.IsNullOrEmpty(json))
            return null;

            try
            {
                // very small and tolerant JSON parse for a single integer value
                var pattern = $"\"{Regex.Escape(key)}\"\\s*:\\s*(\\d+)";
                var m = Regex.Match(json, pattern, RegexOptions.IgnoreCase);
            if (m.Success && int.TryParse(m.Groups[1].Value, out var port))
            {
                if (port >= 1 && port <= 65535)
                    return port;
            }
        }
        catch
        {
            // ignore and fall through to null
        }

        return null;
    }

    private static string? ParseString(string json, string key)
    {
        if (string.IsNullOrEmpty(json))
            return null;

        try
        {
            var pattern = $"\"{Regex.Escape(key)}\"\\s*:\\s*\"([^\"]*)\"";
            var m = Regex.Match(json, pattern, RegexOptions.IgnoreCase);
            if (m.Success)
                return m.Groups[1].Value;
        }
        catch
        {
            // ignore
        }

        return null;
    }
}
