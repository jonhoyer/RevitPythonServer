import pydevd_pycharm

from Autodesk.Revit.DB import Transaction, FilteredElementCollector, Wall


def connect_func():
    pydevd_pycharm.settrace(
        'localhost',
        port=9001,
        stdoutToServer=True,
        stderrToServer=True,
        suspend=False,
    )

    python.SuspendEvent += suspended_handler

    print("waiting...")
    print("waiting...")


def suspended_handler(sender, e):
    print("suspending...")
    doc = sender.ActiveUIDocument.Document
    t = Transaction(doc, "Transaction")
    t.Start()
    doc.Delete(
        FilteredElementCollector(doc).
        WhereElementIsNotElementType().
        OfClass(Wall).ToElementIds())
    t.Commit()
