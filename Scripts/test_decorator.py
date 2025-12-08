from remote_runner_2 import send_test_to_remote

import sys
import os
import pytest

IS_INSIDE_REVIT = False

def revit_test(fn):
    if IS_INSIDE_REVIT:
        return fn
    else:
        def wrapper(*args, **kwargs):
            file_name = os.path.abspath(sys.modules[fn.__module__].__file__)
            try:
                data = send_test_to_remote(file_name, fn.__name__)
                if data is not None and "outcome" in data and data["outcome"] == "failed":
                    fail_from_json(data)
            except Exception as e:
                pytest.fail(f"Test failed: no response from revit", pytrace=False)
        return wrapper

def fail_from_json(data):
    nodeid = data.get("nodeid", "<unknown>")
    fn_name = nodeid.split("::")[-1]
    file = data.get("file", "<unknown>")
    lineno = data.get("lineno", "?")
    longrepr = data.get("longrepr", "")
    error_msg = (
        f"{file}:{lineno} ({fn_name})"
        f"{longrepr}\n"
    )
    pytest.fail(error_msg, pytrace=False)
