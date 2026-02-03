import sys
import os
import pytest
import json
import wrapt

@wrapt.decorator
def revitfixture(wrapped, instance=None, args=None, kwargs=None):
    from remote_runner import send_test_to_remote
    try:
        file_name = os.path.abspath(sys.modules[wrapped.__module__].__file__)
        response = send_test_to_remote(file_name, wrapped.__name__)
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
    yield None

@wrapt.decorator
def revit(wrapped, instance=None, args=None, kwargs=None):
    setattr(wrapped, "__revit__", True)
    if not __builtins__.__contains__("__revit__"):
        from remote_runner import send_test_to_remote
        try:
            file_name = os.path.abspath(sys.modules[wrapped.__module__].__file__)
            response = send_test_to_remote(file_name, wrapped.__name__)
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
    else:
        return wrapped(*args, **kwargs)