def run_path(filename, run_name):
    import traceback, runpy, main
    try:
        runpy.run_path(filename, run_name=run_name)
        main.traceback = None
    except Exception:
        main.traceback = traceback.format_exc()

def run_module(module, run_name):
    import traceback, runpy, main
    try:
        runpy.run_module(module, run_name=run_name)
        main.traceback = None
    except Exception:
        main.traceback = traceback.format_exc()
