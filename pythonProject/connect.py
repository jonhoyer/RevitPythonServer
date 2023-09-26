import pydevd_pycharm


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


def suspended_handler(sender, e):
    doc = sender.ActiveUIDocument.Document
    print("suspending...")
    # t = Transaction(doc, "Transaction")
    # t.Start()
    # doc.Delete(
    #     FilteredElementCollector(doc).
    #     WhereElementIsNotElementType().
    #     OfClass(Wall).ToElementIds())
    # t.Commit()
