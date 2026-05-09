import sys
import os
import pytest
import json
import wrapt
import socket
import inspect
import difflib
import pprint
import traceback

dirname = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
config_file = os.path.join(dirname, "pycharmconnector.json")
with open(config_file, encoding="utf-8") as f:
    config = json.load(f)

HOST = config.get("host")
PORT = int(config.get("testPort"))
REAL_PY = os.environ.get("REAL_PY", sys.executable)
DEBUG = os.environ.get("PYTHON_WRAPPER_DEBUG") in ("1", "true", "True")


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
    with socket.create_connection((HOST, PORT)) as sock:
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
        try:
            report = get_pytest_failure_report()
            main.traceback = report
        except:
            main.traceback = traceback.format_exc()


def get_pytest_failure_report():
    """
    Final consolidated reporter: Displays full method bodies for the stack trace
    and detailed assertion introspection at the failure point.
    """
    report = []
    exc_type, exc_value, tb = sys.exc_info()
    if not tb:
        return "No active exception found."

    # --- 1. CAPTURE THE FULL STACK ---
    current_tb = tb
    frames = []
    while current_tb:
        # if (__python__.PathToPyCharm not in current_tb.tb_frame.__str__()):
        frames.append(current_tb)
        current_tb = current_tb.tb_next

    # --- 2. PRINT THE STACK TRACE (Full Methods) ---
    for i, frame_tb in enumerate(frames):
        f = frame_tb.tb_frame
        f_lineno = frame_tb.tb_lineno
        filepath = f.f_code.co_filename
        filename = os.path.basename(f.f_code.co_filename)
        func_name = f.f_code.co_name

        if filename == 'revittest.py':
            continue

        try:
            # Get the full source of the function and the line it starts on
            lines, start_line = inspect.getsourcelines(f)

            # Pytest Header: filename:definition_line (function_name)
            report.append(f"{filepath}:{start_line} ({func_name})")

            # Print the method body up to the failing/calling line
            for current_idx, line in enumerate(lines):
                actual_line_no = start_line + current_idx

                # We stop printing after the line that failed in this frame
                if actual_line_no > f_lineno:
                    break

                prefix = ">" if actual_line_no == f_lineno else " "
                report.append(f"{prefix}       {line.rstrip()}")

        except Exception:
            report.append(f"{filename}:{f_lineno} ({func_name})")
            report.append(">       (Source unavailable)")

        # If not the last frame, add the pytest separator
        if i < len(frames) - 1:
            report.append(f"{filepath}:{f_lineno}: ")
            report.append("_ " * 40)
            report.append("")

    # --- 3. DEEP INTROSPECTION (Only for the final frame) ---
    last_frame_tb = frames[-1]
    last_frame = last_frame_tb.tb_frame

    try:
        lines, start_line = inspect.getsourcelines(last_frame)
        source_line = lines[last_frame_tb.tb_lineno - start_line].strip()
    except:
        source_line = ""

    if source_line and "==" in source_line:
        try:
            # Extract expressions
            clean_line = source_line.replace("assert", "").strip(" ()")
            parts = clean_line.split("==")
            left_expr, right_expr = parts[0].strip(), parts[1].strip()

            # Retrieve actual values
            left_val = eval(left_expr, last_frame.f_globals, last_frame.f_locals)
            right_val = eval(right_expr, last_frame.f_globals, last_frame.f_locals)

            report.append(f"E       AssertionError: assert {repr(left_val)} == {repr(right_val)}")

            # TYPE-SPECIFIC COMPARISONS
            # Numbers
            if isinstance(left_val, (int, float)) and isinstance(right_val, (int, float)):
                report.append(f"E        +  where {repr(left_val)} = {left_expr}")
                report.append(f"E        +  and   {repr(right_val)} = {right_expr}")

            # Strings
            elif isinstance(left_val, str) and isinstance(right_val, str):
                report.append("E         ")
                diff = list(difflib.ndiff([right_val], [left_val]))
                for line in diff:
                    if line.startswith(('-', '+', '?')):
                        report.append(f"E         {line.rstrip()}")

            # Sets
            elif isinstance(left_val, set) and isinstance(right_val, set):
                extra, missing = left_val - right_val, right_val - left_val
                if extra: report.append(f"E         Extra items: {repr(extra)}")
                if missing: report.append(f"E         Missing items: {repr(missing)}")

            # Collections/Objects
            elif isinstance(left_val, (list, dict, tuple)) or hasattr(left_val, "__dict__"):
                report.append("E         ")
                l_data = vars(left_val) if hasattr(left_val, "__dict__") else left_val
                r_data = vars(right_val) if hasattr(right_val, "__dict__") else right_val
                l_pp, r_pp = pprint.pformat(l_data).splitlines(), pprint.pformat(r_data).splitlines()
                for line in difflib.unified_diff(r_pp, l_pp, n=3, lineterm=''):
                    if line.startswith(('-', '+')) and not (line.startswith('---') or line.startswith('+++')):
                        report.append(f"E         {line}")
        except Exception as e:
            report.append(f"E       {e.__class__.__name__}: {e}")
    else:
        # Fallback if the assertion isn't a comparison or eval failed
        report.append("\n" + traceback.format_exc())

    # Final Summary Footer
    report.append(f"\n{last_frame.f_code.co_filename}:{last_frame_tb.tb_lineno}: AssertionError")

    return "\n".join(report)
