# noinspection PyUnresolvedReferences
import pydevd_pycharm, pydevd
import main
import importlib
import sys


def settrace():
    setattr(main, "python", python)
    setattr(main, "uiapp", uiapp)

    uidoc = uiapp.ActiveUIDocument
    if uidoc is not None:
        setattr(main, "uidoc", uidoc.Document)
        setattr(main, "doc", uidoc.Document)

    pydevd_pycharm.settrace(
        'localhost',
        port=9001,
        stdoutToServer=True,
        stderrToServer=True,
        suspend=False,
    )

    python.ConnectEvent += connect_handler
    python.SuspendEvent += suspend_handler
    python.TerminateEvent += terminate_handler


def connect_handler(sender, e):
    if 'connect' in sys.modules:
        import connect
        importlib.reload(connect)
    else:
        import connect


def suspend_handler(sender, e):
    if 'suspend' in sys.modules:
        import suspend
        importlib.reload(suspend)
    else:
        import suspend


def terminate_handler(sender, e):
    if 'terminate' in sys.modules:
        import terminate
        importlib.reload(terminate)
    else:
        import terminate

    python.ConnectEvent -= connect_handler
    python.SuspendEvent -= suspend_handler
    python.TerminateEvent -= terminate_handler

    pydevd.stoptrace()
