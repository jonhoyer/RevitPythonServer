import sys
import os
import pytest
import json

def revit(fn):
    if not __builtins__.__contains__("__revit__"):
        def wrapper(*args, **kwargs):
            file_name = os.path.abspath(sys.modules[fn.__module__].__file__)
            try:
                from remote_runner import send_test_to_remote
                report_json = send_test_to_remote(file_name, fn.__name__)

                with open(report_json, 'r', encoding='utf-8') as f:
                    report = json.load(f)

                for testcase in report.get('tests', []):
                    if testcase['setup']['outcome'] == 'failed':
                        case = testcase['setup']
                    elif testcase['call']['outcome'] == 'failed':
                        case = testcase['call']
                    elif testcase['teardown']['outcome'] == 'failed':
                        case = testcase['teardown']
                    else:
                        return

                    nodeid = testcase['nodeid']
                    file = nodeid.split("::")[0]
                    fn_name = nodeid.split("::")[-1]

                    error_msg = (
                        f"{file}:{case['crash']['lineno']} ({fn_name})"
                        f"{case['longrepr']}\n"
                    )

                    pytest.fail(error_msg, pytrace=False)
            except Exception as e:
                pytest.fail(f"Test failed: no response from revit", pytrace=False)
            finally:
                if report_json and os.path.exists(report_json):
                    os.remove(report_json)
        return wrapper
    else:
        return fn
