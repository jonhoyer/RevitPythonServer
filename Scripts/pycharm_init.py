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
        port=python.PortNumber,
        stdoutToServer=True,
        stderrToServer=True,
        suspend=False,
    )

    python.SuspendEvent += suspend_handler
    python.RunScriptEvent += run_script_handler
    python.TerminateEvent += terminate_handler


def suspend_handler(sender, e):
    uidoc = uiapp.ActiveUIDocument
    if uidoc is not None:
        setattr(main, "uidoc", uidoc)
        setattr(main, "doc", uidoc.Document)
        setattr(main, "sel", [uidoc.Document.GetElement(id) for id in
                              uidoc.Selection.GetElementIds()])

    sys.path.append(python.SuspendFileFolder)
    if 'suspend' in sys.modules:
        import suspend
        importlib.reload(suspend)
    else:
        import suspend


def run_script_handler(sender, e):
    uidoc = uiapp.ActiveUIDocument
    if uidoc is not None:
        setattr(main, "uidoc", uidoc)
        setattr(main, "doc", uidoc.Document)
        setattr(main, "sel", [uidoc.Document.GetElement(id) for id in
                              uidoc.Selection.GetElementIds()])

    if python.RunScriptPath != "":
        import runpy
        try:
            runpy.run_path(python.RunScriptPath, run_name="__main__")
        except Exception as ex:
            pass


def terminate_handler(sender, e):
    python.SuspendEvent -= suspend_handler
    python.RunScriptEvent -= run_script_handler
    python.TerminateEvent -= terminate_handler

    pydevd.stoptrace()
