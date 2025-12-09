#!/usr/bin/env python3
"""
python_remote_wrapper.py

Usage:
 - Put this on PATH and mark +x (Unix). In PyCharm add this file as the interpreter path.
 - It will behave exactly like the real python EXCEPT when the invocation will run a .py file.
   In that case it sends the script (and args) to HOST:PORT over a socket.
"""

import os
import sys
import json
import socket
import traceback
import subprocess

# Configure your remote server here. By default values are used but you can
# override them by placing a `pycharmconnector.json` next to this script,
# in the current working directory, or in your home directory. You can also
# point to a specific config via the `PYCHARM_CONNECTOR_CONFIG` env var.
CONFIG_FILENAME = "pycharmconnector.json"

def load_config():
    # env override first
    env_path = os.environ.get("PYCHARM_CONNECTOR_CONFIG")
    candidates = []
    if env_path:
        candidates.append(env_path)
    # next to this script
    try:
        script_dir = os.path.dirname(os.path.abspath(__file__))
    except Exception:
        script_dir = None
    if script_dir:
        candidates.append(os.path.join(script_dir, CONFIG_FILENAME))
    # cwd and home
    candidates.append(os.path.join(os.getcwd(), CONFIG_FILENAME))
    candidates.append(os.path.expanduser(os.path.join("~", CONFIG_FILENAME)))

    for p in candidates:
        if not p:
            continue
        try:
            if os.path.exists(p):
                dbg(f"loading config from {p}")
                with open(p, "r", encoding="utf-8") as f:
                    cfg = json.load(f)
                # prefer executePort for the remote runner; fall back to port or PORT
                host = cfg.get("host") or cfg.get("HOST") or cfg.get("debugHost") or "127.0.0.1"
                port = cfg.get("executePort") or cfg.get("port") or cfg.get("PORT") or 5000
                try:
                    port = int(port)
                except Exception:
                    port = 5000
                return host, port
        except Exception:
            # ignore and try next candidate
            dbg(f"failed to load config from {p}: {traceback.format_exc()}")

    return "127.0.0.1", 5000


HOST, PORT = load_config()

# Path to the *real* python binary to exec when delegating.
# If you launch this file with a real python this will be correct (sys.executable).
# If not, set REAL_PY via environment to the absolute real python path.
REAL_PY = os.environ.get("REAL_PY", sys.executable)

# Debug log (set PYTHON_WRAPPER_DEBUG=1 to enable)
DEBUG = os.environ.get("PYTHON_WRAPPER_DEBUG") in ("1", "true", "True")

def dbg(msg):
    if not DEBUG:
        return
    try:
        with open(os.environ.get("PYTHON_WRAPPER_LOG", "/tmp/python_remote_wrapper.log"), "a", encoding="utf-8") as f:
            f.write(msg + "\n")
    except Exception:
        pass

def send_message(message):
    with socket.create_connection((HOST, PORT)) as sock:
        sock.sendall(json.dumps(message).encode("utf-8"))
        sock.shutdown(socket.SHUT_WR)
        while True:
            data = sock.recv(4096*2)
            response = data.decode("utf-8")
            if response.startswith("@stderr"):
                sys.stderr.write(response.removeprefix("@stderr"))
            else:
                sys.stdout.write(data.decode("utf-8"))
            if not data:
                break
        sys.stdout.flush()

def send_test_message(message):
    with socket.create_connection((HOST, PORT)) as sock:
        sock.sendall(json.dumps(message).encode("utf-8"))
        sock.shutdown(socket.SHUT_WR)
        response = bytearray()
        while True:
            data = sock.recv(4096)
            if not data:
                break
            response.extend(data)
            sys.stdout.write(data.decode("utf-8"))
            sys.stdout.flush()
        return json.loads(response.decode("utf-8")) if response else None

def send_test_to_remote(filename, methodname):
    message = {
        "command": "pytest",
        "filename": filename,
        "methodname": methodname
    }
    return send_test_message(message)

def execute_remote(args):
    if not args:
        dbg("Usage: remote_runner <script.py|pytest> [args...]")
        sys.exit(1)

    # Otherwise treat as plain script
    script_path = args[0]
    if not os.path.exists(script_path):
        dbg(f"Script not found: {script_path}")
        sys.exit(1)

    message = {
        "command": "exec",
        "filename": os.path.abspath(script_path),
        "args": args[1:]
    }
    send_message(message)

def delegate_to_real_python(argv):
    # Run the real interpreter and wait, preserving exit code
    try:
        completed = subprocess.run([REAL_PY] + argv[1:], check=False)
        sys.exit(completed.returncode)
    except Exception as e:
        print(f"python_remote: failed to run real python: {e}", file=sys.stderr)
        sys.exit(1)

def find_pycharm_project_root(start_path):
    path = os.path.abspath(start_path)
    if os.path.isfile(path):
        path = os.path.dirname(path)
    prev = None
    while path and path != prev:
        if os.path.isdir(os.path.join(path, ".idea")):
            return path
        prev = path
        path = os.path.dirname(path)
    return None

def main(argv):
    dbg("wrapper start: argv=" + repr(argv) + " REAL_PY=" + repr(REAL_PY))
    if argv.__len__() == 2 and find_pycharm_project_root(argv[1]) != None:
        execute_remote(argv[1:])
    else:
        # Delegate everything else to the real python executable: exact handover
        dbg("delegating to REAL_PY using os.execv (no extra output)")
        try:
            delegate_to_real_python(argv)
        except Exception:
            dbg("execv failed:\n" + traceback.format_exc())
            print("python_remote: execv to real python failed", file=sys.stderr)
            raise

if __name__ == "__main__":
    main(sys.argv)
