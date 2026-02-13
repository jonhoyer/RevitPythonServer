import sys
import os
import pytest
import json
import wrapt

try:
    config_file = os.path.join(os.path.dirname(os.path.abspath(__file__)), "pycharmconnector.json")
    with open(p, "r", encoding="utf-8") as f:
        config = json.load(f)
    HOST = config.get("host") or "127.0.0.1"
    TEST_PORT = int(config.get("testPort")) or 9003
except Exception:
    HOST, TEST_PORT = "127.0.0.1", 9003


@wrapt.decorator
def revit(wrapped, instance=None, args=None, kwargs=None):
    if not __builtins__.__contains__("__revit__"):
        module = sys.modules[wrapped.__module__]
        file = os.path.abspath(module.__file__)
        response = send_test_message(file, wrapped.__name__)
        if response != None:
            pytest.fail(
                f"{response}\n"
                if not response.startswith("@stderr")
                else f"An Exception occured while executing the test in revit: {response.removeprefix("@stderr")}",
                pytrace=False)
        def generator():
            yield None
        return generator()
    else:
        return wrapped(*args, **kwargs)


def send_test_message(filename, methodname):
    with socket.create_connection((HOST, TEST_PORT)) as sock:
        sock.sendall(json.dumps({
            "filename": filename,
            "methodname": methodname
        }).encode("utf-8"))
        sock.shutdown(socket.SHUT_WR)
        response = bytearray()
        while True:
            data = sock.recv(4096)
            if not data:
                break
            response.extend(data)
        return response.decode("utf-8") if response else None

        
def run_test_method(method, args, kwargs):
    import traceback, runpy, main
    try:
        return method.__wrapped__(*args, **kwargs)
    except Exception:
        from generate_pytest_report import get_pytest_failure_report
        main.traceback = get_pytest_failure_report()
