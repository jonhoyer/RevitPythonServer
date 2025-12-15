def run_path(path, run_name):
    import traceback, runpy, main
    try:
        runpy.run_path(path, run_name=run_name)
        main.traceback = None
    except Exception:
        main.traceback = traceback.format_exc()
