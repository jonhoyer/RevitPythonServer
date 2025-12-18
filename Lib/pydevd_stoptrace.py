import sys
import threading

def stoptrace():
    # 1. Remove the trace function from the main thread
    sys.settrace(None)
    # 2. Remove the trace function from all running threads
    # (The debugger often attaches to multiple threads)
    for thread in threading.enumerate():
        if hasattr(thread, "_trace_func"):
            thread._trace_func = None
    # 3. Explicitly tell pydevd to stop (if the module is loaded)
    try:
        import pydevd_pycharm
        pydevd_pycharm.stoptrace()
    except ImportError:
        pass
