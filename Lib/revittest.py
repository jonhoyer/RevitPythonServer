import sys
import os
import pytest
import json

def revit(fn):
    if not __builtins__.__contains__("__revit__"):
        def wrapper(*args, **kwargs):
            file_name = os.path.abspath(sys.modules[fn.__module__].__file__)
            response = None
            try:
                from remote_runner import send_test_to_remote
                response = send_test_to_remote(file_name, fn.__name__)

                if (response.startswith("@stderr")):
                    pytest.fail(response.removeprefix("@stderr"), pytrace=False)
                    return
                elif os.path.exists(response):
                    with open(response, 'r', encoding='utf-8') as f:
                        report = json.load(f)

                    exitcode = int(report['exitcode'])
                    if exitcode == 0:
                        return
                    elif exitcode == 1:
                        for testcase in report['tests']:
                            if testcase['setup']['outcome'] == 'failed':
                                case = testcase['setup']
                            elif testcase['call']['outcome'] == 'failed':
                                case = testcase['call']
                            elif testcase['teardown']['outcome'] == 'failed':
                                case = testcase['teardown']
                            else:
                                continue
                            nodeid = testcase['nodeid'].split("::")
                            file = nodeid[0]
                            fn_name = nodeid[-1]
                            error_msg = (
                                f"{file}:{case['crash']['lineno']} ({fn_name})"
                                f"{case['longrepr']}\n"
                            )
                            pytest.fail(error_msg, pytrace=False)
                        return
                    elif exitcode == 2:
                        return
                    elif exitcode == 3:
                        return
                    elif exitcode == 4:
                        for collector in report['collectors']:
                            pytest.fail(collector['longrepr'], pytrace=False)
                        return
                    elif exitcode == 5:
                        return
            except Exception as e:
                pytest.fail(f"Test failed: {e}", pytrace=False)
            finally:
                if response and os.path.exists(response):
                    os.remove(response)
        return wrapper
    else:
        return fn
