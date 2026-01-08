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

def run_test_method(method, args, kwargs):
    import traceback, runpy, main
    from generate_pytest_report import get_pytest_failure_report
    try:
        result = method(*args, **kwargs)
        if result is not None:
            for x in result:
                return x
        return
    except Exception:
        main.traceback = get_pytest_failure_report()
