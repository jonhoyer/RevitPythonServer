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

Create a virtual environment and install [revit-rpc](https://pypi.org/project/revit-rpc/):

```powershell
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install revit-rpc
```

Point `pythonPath` in `pythonserver.json` at `.venv`, then restart Revit.

---

## What gets exposed to Python

The add-in keeps these names available inside the `revit_rpc` module:

| Name | Updates when |
|---|---|
| `__revit__` | Once, at Revit startup (`UIApplication`) |
| `view` | Active view changes |
| `doc` | Active view changes |
| `uidoc` | Active view changes |
| `selection` | Selection changes |

Your external Python client connects to the RPC server on the configured `host` and `port`.

---

## License

See repository license file for details.
