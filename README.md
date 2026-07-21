# Revit Python Server

![Revit API](https://img.shields.io/badge/Revit%20API-2022-blue.svg) ![Revit API](https://img.shields.io/badge/Revit%20API-2023-blue.svg) ![Revit API](https://img.shields.io/badge/Revit%20API-2024-blue.svg) ![Revit API](https://img.shields.io/badge/Revit%20API-2025-blue.svg) ![Revit API](https://img.shields.io/badge/Revit%20API-2026-blue.svg) ![Platform](https://img.shields.io/badge/platform-Windows-lightgray.svg) ![Python](https://img.shields.io/badge/python-3.9+-3776AB.svg?logo=python&logoColor=white)

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4.svg) ![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4.svg)

[![GitHub release](https://img.shields.io/github/v/release/fireschnupfen/PyCharmConnector?label=Download)](https://github.com/fireschnupfen/PyCharmConnector/releases/latest)

Revit Python Server connects Autodesk Revit to the outside world. Install this add-in once, and you can run Python code against your open Revit model from almost any remote Python process — a script in VS Code or Cursor, a Jupyter notebook, a PyCharm debug session, or any other client that speaks [revit-rpc](https://pypi.org/project/revit-rpc/).

Instead of embedding your workflow inside Revit, you keep working in the Python environment and editor you already use. Revit stays in sync in the background: the active view, document, and selection are kept up to date so your remote code always sees the current session.

Typical uses include interactive development, automation prototypes, and tooling that needs live access to Revit while you iterate in Python elsewhere.

---

## Installation

Download the latest **`RevitPythonServer.msi`** from [GitHub Releases](https://github.com/fireschnupfen/PyCharmConnector/releases/latest).

The installer detects which Revit versions are on your machine (2022, 2023, 2024, 2025, or 2026) and installs the add-in only for those versions. No administrator rights required.

1. **Close Revit**
2. Run the MSI and follow the wizard
3. Set up your Python environment and edit `pythonserver.json` (see below)
4. Restart Revit

Files are installed to:

```
%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer.addin
%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer\
```

`pythonserver.json` is created on first install only — upgrades keep your existing config.

### Uninstall

Remove **Revit Python Server** under **Settings → Apps → Installed apps**, or run:

```powershell
msiexec /x RevitPythonServer.msi
```

---

## Configuration

After installation, edit `pythonserver.json` for each Revit version you use. The file lives next to `RevitPythonServer.dll`:

```
%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer\pythonserver.json
```

```json
{
    "host": "127.0.0.1",
    "port": 9001,
    "pythonPath": "C:\\Users\\you\\project\\.venv"
}
```

### `host` and `port`

These settings define **where the RPC server inside Revit listens** for incoming connections. When Revit starts, the add-in starts a background server on this address and waits for commands sent from an external Python process running [revit-rpc](https://pypi.org/project/revit-rpc/).

| Property | Description |
|---|---|
| `host` | Network address the server binds to |
| `port` | TCP port the server listens on (1–65535) |

The default values shown above are a good starting point:

- **`127.0.0.1`** is the loopback address — also known as **localhost**. It means only processes on the same machine can connect to Revit. This is the typical setup when your Python script runs locally in VS Code, Cursor, PyCharm, or a terminal on the same PC.
- **`9001`** is the TCP port the server listens on. Your remote Python client must connect to the same port.

These defaults match what the standard `revit-rpc` package expects out of the box, so you usually do not need to change them unless you have a specific reason (for example, a port conflict or connecting from another machine on your network).

### `pythonPath`

| Property | Description |
|---|---|
| `pythonPath` | Path to a Python base install, virtual environment, or runtime DLL |

This tells the add-in which Python environment to load inside Revit. It must be the same environment where you installed `revit-rpc`.

### Python path resolution

`pythonPath` accepts three forms. The resolver picks the runtime DLL automatically:

**1. Virtual environment directory** (recommended)

Point at the venv root. If no DLL is found there, `pyvenv.cfg` is read and the base install from the `home = ...` entry is used:

```json
"pythonPath": "C:\\Users\\you\\project\\.venv"
```

**2. Base Python installation**

Point at the install folder containing `pythonNN.dll` directly:

```json
"pythonPath": "C:\\Users\\you\\AppData\\Local\\Python\\pythoncore-3.14-64"
```

**3. Direct DLL path**

Still supported for explicit configuration:

```json
"pythonPath": "C:\\Users\\you\\project\\.venv\\Scripts\\python314.dll"
```

The resolver matches DLL names like `python39.dll`, `python311.dll`, and `python314.dll` — any `python` followed by two or three digits.

---

## Python environment setup

Revit Python Server loads Python **inside Revit** via [pythonnet](https://pythonnet.github.io/). Your external scripts use the same environment as a **client** via the [revit-rpc](https://github.com/fireschnupfen/revit-rpc) package. Both sides must use the **same virtual environment** — that is what `pythonPath` in `pythonserver.json` points to.

### Requirements

| | |
|---|---|
| **Python** | 3.9 or newer (64-bit) |
| **OS** | Windows — Revit and pythonnet are Windows-only |
| **Package** | `revit-rpc` installed in the venv you configure |

Use a dedicated virtual environment per project rather than your system Python. That keeps dependencies isolated and makes the path in `pythonserver.json` stable.

### Step-by-step

**1. Install revit-rpc in you virtual enviroment**

```powershell
pip install revit-rpc
```

**2. Point Revit at the venv**

Edit `pythonserver.json` and set `pythonPath` to the venv root or your default python installation (use double backslashes on Windows):

```json
"pythonPath": "C:\\Users\\you\\my-revit-project\\.venv"
```

**3. Select the same interpreter in your editor**

In VS Code, Cursor, or PyCharm, set the Python interpreter to `.venv\Scripts\python.exe`. Your IDE, terminal, and Revit will then all use the same packages.

**4. Start Revit**

Revit reads `pythonserver.json` at startup. After changing `pythonPath` start Revit, or close and reopen it.

### Verify the setup

1. Open Revit with a project loaded — if `revit-rpc` is missing from the configured venv, Revit shows an error dialog on startup.
2. From the activated venv, run a small script (see [Using revit-rpc](#using-revit-rpc) below).
3. If the connection fails, check that `host`/`port` in `pythonserver.json` match the client defaults (`127.0.0.1:9001`) and that no firewall is blocking localhost traffic.

---

## Using revit-rpc

[revit-rpc](https://github.com/fireschnupfen/revit-rpc) is the client library that talks to the RPC server started by this add-in. You write ordinary Python functions, decorate them with `@revit`, and call them from your IDE or terminal — execution happens on Revit's main thread, and the return value is sent back to your process.

For full API details, examples, and pytest patterns, see the [revit-rpc repository](https://github.com/fireschnupfen/revit-rpc).

### Before you run anything

1. Revit is open with a document loaded.
2. Revit Python Server is installed and `pythonserver.json` is configured.
3. Your script runs in the **same venv** where `revit-rpc` is installed.
4. `host` and `port` in `pythonserver.json` match the client (defaults: `127.0.0.1` and `9001`).

### Quick start

```python
from revit_rpc import revit

@revit
def get_document_title():
    return doc.Title

print(get_document_title())
```

Save as `hello_revit.py`, activate your venv, and run:

```powershell
python hello_revit.py
```

The `@revit` decorator serialises the function call, sends it over a local socket to Revit, runs it on Revit's main thread, and returns the result. From your script's perspective it looks like a normal function call.

### The `@revit` decorator

Any function marked with `@revit` runs inside Revit. The function body has full access to the Revit API.

```python
from revit_rpc import revit

@revit
def count_walls():
    from Autodesk.Revit.DB import FilteredElementCollector, Wall
    return FilteredElementCollector(doc).OfClass(Wall).GetElementCount()

print(f"Walls in model: {count_walls()}")
```

**Important rules:**

- **Import Revit modules inside the function**, not at the top of the file — `Autodesk.Revit.*` only exists in Revit's Python runtime.
- **Prefer returning plain Python values** (strings, numbers, lists, dicts). Revit API objects that cannot be serialised are returned as lightweight **proxy** objects you can pass into later `@revit` calls.
- **Wrap model changes in a `Transaction`** — see the example below.

### Revit context globals

Inside `@revit` functions, Revit Python Server keeps these names up to date automatically:

| Name | Description | Updates when |
|---|---|---|
| `__revit__` | `UIApplication` | Revit startup |
| `view` | Active view | Active view changes |
| `doc` | Active document | Active view changes |
| `uidoc` | `UIDocument` for the active document | Active view changes |
| `selection` | List of selected elements | Selection changes |

You can use the convenience globals (`doc`, `view`, `selection`) or go through `__revit__` directly — for example `__revit__.ActiveUIDocument.Document` is equivalent to `doc` while that view is active.

```python
@revit
def list_selection_names():
    return [el.Name for el in selection]
```

### Modifying the model

Operations that change the Revit model must run inside a `Transaction`:

```python
from revit_rpc import revit

@revit
def set_wall_comment(wall_proxy, comment_text):
    from Autodesk.Revit.DB import Transaction, BuiltInParameter

    t = Transaction(doc, "Set Wall Comment")
    t.Start()
    wall_proxy.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS).Set(comment_text)
    t.Commit()

    return wall_proxy.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS).AsString()
```

For more examples view the [revit-rpc](https://github.com/fireschnupfen/revit-rpc) github repo.

---

## License

See repository license file for details.
