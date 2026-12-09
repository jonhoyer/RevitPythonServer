using System;
using System.Diagnostics;
using System.IO;

namespace RevitPythonServer;

public static class Logger
{
    private static readonly object Lock = new();
    private static readonly string LogPath;

    static Logger()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            localAppData = Path.GetTempPath();
        }

        var folder = Path.Combine(localAppData, "RevitPythonServer");
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch
        {
        }

        LogPath = Path.Combine(folder, "RevitPythonServer.log");
    }

    public static string LogFilePath => LogPath;

    public static void Info(string message) => Write("INFO", message, null);

    public static void Error(string message, Exception? ex = null) => Write("ERROR", message, ex);

    public static void Warning(string message, Exception? ex = null) => Write("WARN", message, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
        if (ex != null)
            line += Environment.NewLine + ex;

        lock (Lock)
        {
            try
            {
                var dir = Path.GetDirectoryName(LogPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.AppendAllText(LogPath, line + Environment.NewLine);
            }
            catch
            {
            }
        }

#if DEBUG
        Debug.WriteLine(line);
#endif
    }
}
