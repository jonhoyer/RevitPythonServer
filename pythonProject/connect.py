import pydevd_pycharm

from Autodesk.Revit.DB import Transaction


def connect_func():
    pydevd_pycharm.settrace(
        'localhost',
        port=9001,
        stdoutToServer=True,
        stderrToServer=True,
        suspend=True,
    )

    doc = uiapp.ActiveUIDocument.Document
    t = Transaction(doc, "T")

    t.Start()

    t.Commit()
