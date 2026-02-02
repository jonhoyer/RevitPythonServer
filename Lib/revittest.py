import sys
import os
import pytest
import json

# my_pytest.py
def revitfixture(func):
    # We simply flag the function so C# can find it later
    func._is_fixture = True
    return func

def revit(fn):
    if not __builtins__.__contains__("__revit__"):
        def wrapper(*args, **kwargs):
            from remote_runner import send_test_to_remote
            try:
                file_name = os.path.abspath(sys.modules[fn.__module__].__file__)
                response = send_test_to_remote(file_name, fn.__name__)

                if response != None:
                    if (response.startswith("@stderr")):
                        pytest.fail(f"An Exception occured while executing the test in revit: {response.removeprefix("@stderr")}", pytrace=False)
                        return
                    error_msg = (
                        f"{response}\n"
                    )
                    pytest.fail(error_msg, pytrace=False)
            except Exception as e:
                pytest.fail(f"An Excpetion occured while trying to execute the test: {e}", pytrace=False)
        return wrapper
    else:
        return fn
