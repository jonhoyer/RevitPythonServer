import sys
import os
import pytest
import json
import wrapt

@wrapt.decorator
def revit(wrapped, instance=None, args=None, kwargs=None):
    if not __builtins__.__contains__("__revit__"):
        import remote_runner
        module = sys.modules[wrapped.__module__]
        file = os.path.abspath(module.__file__)
        response = remote_runner.send_test_to_remote(file, wrapped.__name__)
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
