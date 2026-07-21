# Revit Python Server

A Revit add-in that embeds a Python runtime inside Revit and exposes a background RPC server via [revit-rpc](https://pypi.org/project/revit-rpc/). Use it to drive Revit from an external Python process — for example from VS Code, Cursor, or PyCharm — while keeping the live Revit session, active view, and current selection in sync.

When Revit starts, the add-in:

1. Loads your Python environment from `pythonserver.json`
2. Initializes [pythonnet](https://github.com/pythonnet/pythonnet) against the resolved `pythonNN.dll`
3. Injects the Revit `UIApplication` into the `revit_rpc` module as `__revit__`
4. Starts a background server on the configured host and port
5. Keeps `view`, `doc`, `uidoc`, and `selection` updated as you work in Revit

---

## Requirements

| Component | Details |
|---|---|
| **Autodesk Revit** | 2022, 2024, 2025, or 2026 (match your build configuration) |
| **.NET SDK** | [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) for Revit 2025/2026 |
| **.NET Framework 4.8 Developer Pack** | Required additionally for Revit 2022/2024 builds |
| **Python** | Any supported version with a `pythonNN.dll` / `pythonNNN.dll` runtime |
| **revit-rpc** | Installed in the Python environment pointed to by `pythonPath` |

Revit must be installed at the default location:

```
C:\Program Files\Autodesk\Revit {version}\
```

---

## Build

Open the project folder in VS Code or Cursor. No `.sln` file is required — the `.csproj` is enough.

Pick the configuration that matches your installed Revit version:

| Configuration | Revit | Target framework |
|---|---|---|
| `2022` | Revit 2022 | .NET Framework 4.8 |
| `2024` | Revit 2024 | .NET Framework 4.8 |
| `2025` | Revit 2025 | .NET 8 |
| `2026` | Revit 2026 | .NET 8 |

```powershell
dotnet build RevitPythonServer.csproj -c 2026
```

Replace `2026` with your Revit version.

**Close Revit before building.** The post-build step copies output into the Revit add-ins folder and will fail if Revit has the DLL locked.

On success, build output is copied to:

```
%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer\
```

---

## Installation

### Automatic (via build)

The build copies the DLL, PDB, `pythonserver.json`, and `RevitPythonServer.addin` into the add-in folder above.

Revit only loads `.addin` manifests from the version root, not from subfolders. Ensure the manifest ends up here:

```
%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer.addin
```

with the assembly path pointing at the subfolder:

```xml
<Assembly>RevitPythonServer\RevitPythonServer.dll</Assembly>
```

If the manifest was copied into the subfolder by the build, move it one level up manually.

### Manual

1. Copy the build output from `bin\{version}\` to `%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer\`
2. Place `RevitPythonServer.addin` in `%APPDATA%\Autodesk\Revit\Addins\{version}\`
3. Copy and edit `pythonserver.json` into the `RevitPythonServer\` folder alongside the DLL

Restart Revit. The add-in loads automatically on startup.

---

## Configuration

`pythonserver.json` lives next to `RevitPythonServer.dll`:

```json
{
    "host": "127.0.0.1",
    "port": 9001,
    "pythonPath": "C:\\Users\\you\\project\\.venv"
}
```

| Property | Description |
|---|---|
| `host` | Address the background RPC server binds to |
| `port` | TCP port for the RPC server (1–65535) |
| `pythonPath` | Path to a Python base install, virtual environment, or runtime DLL |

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

Create a virtual environment and install `revit-rpc`:

```powershell
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install revit-rpc
```

Point `pythonPath` in `pythonserver.json` at `.venv`, then rebuild or copy the config into the add-in folder.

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

Your external Python client connects to the RPC server started by `revit_rpc.server` on the configured `host` and `port`.

---

## Debugging

### Attach from VS Code / Cursor

1. Start Revit with the add-in loaded
2. Run **Attach to Revit (.NET 8 / CoreCLR)** from the debug panel (`.vscode/launch.json`)
3. Pick the `Revit.exe` process

For Revit 2022/2024 (.NET Framework), use a `clr` attach configuration instead.

### Logs

Errors are written to a log file next to the DLL:

```
%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer\PyCharmConnector.log
```

Check this file first when startup fails.

---

## Troubleshooting

| Symptom | Likely cause |
|---|---|
| Build fails copying DLL | Revit is still running — close it and rebuild |
| "pythonserver.json is missing or invalid" | Config not next to the DLL, or JSON syntax error |
| "revit-rpc package is not installed" | `pip install revit-rpc` in the configured environment |
| Python path error on startup | `pythonPath` does not exist, or no DLL / `pyvenv.cfg` found |
| Add-in not loading | `.addin` manifest not in the Revit `{version}` add-ins root |

---

## Project structure

```
RevitPythonServer/
├── ExternalApplication.cs   # Revit entry point, event handlers, config loading
├── Python.cs                # pythonnet setup and Revit context injection
├── PythonPathResolver.cs    # Resolves pythonPath to DLL + PYTHONHOME
├── Logger.cs                # File-based error logging
├── pythonserver.json        # Local config template (copied on build)
├── RevitPythonServer.addin  # Revit manifest
└── RevitPythonServer.csproj # Multi-version Revit build targets
```

---

## License

See repository license file for details.
