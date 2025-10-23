using Python.Runtime;
using System;
using System.Collections.Generic;
using System.IO;

namespace PyCharmConnector
{
    public class PythonFileChangeMonitor : IDisposable
    {
        private readonly string _projectPath;
        private readonly FileSystemWatcher _watcher;
        private readonly HashSet<string> _pythonFiles = new();

        public PythonFileChangeMonitor(string projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                throw new ArgumentException("projectPath must not be null, empty or whitespace.", nameof(projectPath));

            string fullPath = Path.GetFullPath(projectPath);

            if (!Directory.Exists(fullPath))
                throw new DirectoryNotFoundException($"The project directory does not exist: {fullPath}");

            _projectPath = fullPath;
            _watcher = new FileSystemWatcher(_projectPath, "*.py")
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName
            };
            _watcher.Changed += OnFileChanged;
            _watcher.Created += OnFileChanged;
            _watcher.Renamed += OnFileChanged;
            _watcher.Deleted += OnFileChanged;
            IndexPythonFiles();
        }

        public void Start() => _watcher.EnableRaisingEvents = true;
        public void Stop() => _watcher.EnableRaisingEvents = false;

        private void IndexPythonFiles()
        {
            foreach (var file in Directory.EnumerateFiles(_projectPath, "*.py", SearchOption.AllDirectories))
            {
                _pythonFiles.Add(Path.GetFullPath(file));
            }
        }

        private void OnFileChanged(object sender, FileSystemEventArgs e)
        {
            string changedFile = Path.GetFullPath(e.FullPath);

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
                        && module.__file__ == changedFile)
                    {
                        sys.modules.pop(key);
                        break;
                    }
                }
            }
        }

        public void Dispose()
        {
            _watcher.Dispose();
        }
    }
}