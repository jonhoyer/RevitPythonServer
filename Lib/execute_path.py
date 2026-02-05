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

def run_test_method(method, args, kwargs):
    import traceback, runpy, main
    try:
        return method.__wrapped__(*args, **kwargs)
    except Exception:
        from generate_pytest_report import get_pytest_failure_report
        main.traceback = get_pytest_failure_report()
