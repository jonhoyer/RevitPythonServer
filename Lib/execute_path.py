def run_path(filename, run_name):
    import traceback, runpy, main
    try:
        return runpy.run_path(filename, run_name=run_name)
    except Exception:
        main.traceback = traceback.format_exc()


def run_module(module, run_name):
    import traceback, runpy, main
    try:
        return runpy.run_module(module, run_name=run_name)
    except Exception:
        main.traceback = traceback.format_exc()
