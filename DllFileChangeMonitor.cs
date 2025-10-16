using Python.Runtime;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace PyCharmConnector
{
    public static class DllFileChangeMonitor
    {
        private static string _directoryPath = string.Empty;
        private static FileSystemWatcher _watcher;

        public static string DirectoryPath
        {
            get => _directoryPath;
            set
            {
                if (_directoryPath == value)
                    return;
                Stop();
                _directoryPath = value;
                Start();
                TriggerChangeForAllDlls();
            }
        }

        public static void Start()
        {
            if (string.IsNullOrEmpty(_directoryPath))
                return;
            _watcher = new FileSystemWatcher(_directoryPath, "*.dll")
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName
            };
            _watcher.EnableRaisingEvents = true;
            _watcher.Changed += OnFileChanged;
            _watcher.Created += OnFileChanged;
        }

        public static void Stop()
        {
            if (_watcher != null)
            {
                _watcher.EnableRaisingEvents = false;
                _watcher.Changed -= OnFileChanged;
                _watcher.Created -= OnFileChanged;
                _watcher.Dispose();
                _watcher = null;
            }
        }

        private static void OnFileChanged(object sender, FileSystemEventArgs e)
        {
            string changedFile = Path.GetFullPath(e.FullPath);
            ConnectorApplication.Python.NewFiles.Add(new FileInfo(changedFile));
        }

        private static void TriggerChangeForAllDlls()
        {
            if (string.IsNullOrEmpty(_directoryPath) || !Directory.Exists(_directoryPath))
                return;
            var dllFiles = Directory.GetFiles(_directoryPath, "*.dll", SearchOption.AllDirectories);
            foreach (var file in dllFiles)
                ConnectorApplication.Python.NewFiles.Add(new FileInfo(file));
        }
    }
}