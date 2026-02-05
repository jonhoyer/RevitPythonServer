using Python.Runtime;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace PyCharmConnector
{
    public static class AssemblyFileMonitor
    {
        private static string _directoryPath = string.Empty;
        private static FileSystemWatcher _watcher;

        public static HashSet<FileInfo> NewFiles = new();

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
            NewFiles.Add(new FileInfo(changedFile));
        }

        private static void TriggerChangeForAllDlls()
        {
            if (string.IsNullOrEmpty(_directoryPath) || !Directory.Exists(_directoryPath))
                return;
            var dllFiles = Directory.GetFiles(_directoryPath, "*.dll", SearchOption.AllDirectories);
            foreach (var file in dllFiles)
                NewFiles.Add(new FileInfo(file));
            UpdateAssemblies();
        }

        public static bool UpdateAssemblies()
        {
            bool @return = false;

            var loadedFiles = new HashSet<FileInfo>();

            var allFiles = new DirectoryInfo(DirectoryPath).GetFiles("*.dll").ToHashSet();

            if (NewFiles.Count > 0)
                foreach (var file in allFiles)
                    if (LoadAssemblyFile(file, ref allFiles, ref NewFiles, ref loadedFiles))
                        @return = true;

            NewFiles.Clear();

            return @return;
        }

        public static bool LoadAssemblyFile(FileInfo currentFile,
            ref HashSet<FileInfo> allFiles,
            ref HashSet<FileInfo> newFiles,
            ref HashSet<FileInfo> loadedFiles)
        {
            var allFilePaths = allFiles.Select(x => x.FullName);
            var newFilePaths = newFiles.Select(x => x.FullName);
            var loadedFilePaths = loadedFiles.Select(x => x.FullName);

            bool load = false;

            if (loadedFilePaths.Contains(currentFile.FullName))
                return true;

            if (newFilePaths.Contains(currentFile.FullName))
                load = true;

            var assembly = Assembly.Load(File.ReadAllBytes(currentFile.FullName));
            foreach (var asmbName in assembly.GetReferencedAssemblies())
            {
                var dllName = $"{asmbName.Name}.dll";
                if (loadedFiles.FirstOrDefault(f => f.Name == dllName) is { } lFile)
                {
                    if (newFilePaths.Contains(lFile.FullName))
                        load = true;
                    continue;
                }

                foreach (var file in allFiles)
                {
                    if (file.Name == dllName)
                    {
                        if (LoadAssemblyFile(file, ref allFiles, ref newFiles, ref loadedFiles)) load = true;
                        break;
                    }
                }
            }

            if (load)
            {
                try
                {
                    Assembly.Load(File.ReadAllBytes(currentFile.FullName));
                }
                catch (Exception)
                {
                }

                using (Py.GIL())
                {
                    dynamic sys = Py.Import("sys");
                    var keys = sys.modules.keys();
                    foreach (PyObject key in keys)
                    {
                        dynamic module = sys.modules.get(key);

                        if (module == null)
                            continue;

                        if (module.__dict__.__contains__("__file__")
                            && module.__file__ == currentFile.Name)
                        {
                            sys.modules.pop(key);
                            break;
                        }
                    }
                }
            }

            loadedFiles.Add(currentFile);

            return load;
        }
    }
}