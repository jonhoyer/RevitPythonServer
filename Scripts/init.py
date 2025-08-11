# noinspection PyUnresolvedReferences
import pydevd_pycharm, pydevd
import main
import importlib
import sys

import clr

from System.IO import FileMode, FileAccess, FileShare, Path, File
from System import Byte
from System.IO import FileStream
from System.IO import FileAttributes


def settrace():
    setattr(main, "python", python)
    setattr(main, "uiapp", uiapp)

    pydevd_pycharm.settrace(
        'localhost',
        port=5678,
        stdoutToServer=True,
        stderrToServer=True,
        suspend=False,
    )

    python.SuspendEvent += suspend_handler
    python.RunScriptEvent += run_script_handler
    python.TerminateEvent += terminate_handler


def suspend_handler(sender, e):
    temp_dir = Path.GetTempPath()
    temp_file_name = "suspend.py"
    temp_file_path = Path.Combine(temp_dir, temp_file_name)

    line = "pass # Temporary proxy file for process suspension. Editing will have no affect\n"
    data = bytearray(line.encode("utf-8"))

    fs = FileStream(temp_file_path, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite)
    fs.Write(data, 0, len(data))
    fs.Flush()
    fs.Close()

    File.SetAttributes(temp_file_path, File.GetAttributes(temp_file_path) | FileAttributes.ReadOnly)

    uidoc = uiapp.ActiveUIDocument
    if uidoc is not None:
        setattr(main, "uidoc", uidoc)
        setattr(main, "doc", uidoc.Document)
        setattr(main, "sel", [uidoc.Document.GetElement(id) for id in
                              uidoc.Selection.GetElementIds()])

    sys.path.append(temp_dir)
    if 'suspend' in sys.modules:
        import suspend
        importlib.reload(suspend)
    else:
        import suspend

    File.SetAttributes(temp_file_path, FileAttributes.Normal)
    File.Delete(temp_file_path)


def run_script_handler(sender, e):
    sys.path.append(r"C:\Users\hoyer\source\repos\fireschnupfen\PythonProject\commands\modelling")
    if 'batch_set_wall_joins' in sys.modules:
        import batch_set_wall_joins
        importlib.reload(batch_set_wall_joins)
    else:
        import batch_set_wall_joins


def terminate_handler(sender, e):
    python.SuspendEvent -= suspend_handler
    python.RunScriptEvent -= run_script_handler
    python.TerminateEvent -= terminate_handler

    pydevd.stoptrace()
