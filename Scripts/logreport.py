import pytest
import socket
import json

def pytest_runtest_logreport(report: pytest.TestReport):
    """
    Hook called by pytest after each test phase (setup/call/teardown).
    Sends failed test information over the socket.
    """
    if (report.when == "call"):
        if report.failed:
            report_info = {
                "nodeid": report.nodeid,   # e.g., "test_file.py::TestClass::test_func"
                "when": report.when,       # "setup" | "call" | "teardown"
                "outcome": report.outcome, # "failed"
                "file": "",
                "lineno": None,
                "message": "",
                "longrepr": str(report.longrepr),  # full formatted traceback
            }
            if hasattr(report.longrepr, "reprcrash"):
                crash = report.longrepr.reprcrash
                report_info["file"] = crash.path
                report_info["lineno"] = crash.lineno
                report_info["message"] = crash.message
        else:
            report_info = {
                "nodeid": report.nodeid,
                "when": report.when,
                "outcome": report.outcome,
                "file": "",
                "lineno": None,
                "message": "",
                "longrepr": "",
            }

        pytest.logreport = json.dumps(report_info, ensure_ascii=False)
