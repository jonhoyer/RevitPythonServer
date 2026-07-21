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
| **Autodesk Revit** | 2022, 2023, 2024, 2025, or 2026 (to run the add-in) |
| **.NET SDK** | [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) — builds all targets without Revit installed |
| **.NET Framework 4.8 Developer Pack** | Required to compile the net48 targets (2022–2024) |
| **Python** | Any supported version with a `pythonNN.dll` / `pythonNNN.dll` runtime |
| **revit-rpc** | Installed in the Python environment pointed to by `pythonPath` |

Revit API references come from [Nice3point Revit API NuGet packages](https://github.com/Nice3point/RevitApi), so you do **not** need Revit installed to build the MSI or compile any configuration.

End users must have Revit installed at the default location:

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
| `2023` | Revit 2023 | .NET Framework 4.8 |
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

## Installation (MSI)

The installer detects which Revit versions are installed on the machine (by looking in `Program Files\Autodesk\`) and only installs the add-in for those versions.

### End users

1. Download `RevitPythonServer.msi` from [GitHub Releases](https://github.com/fireschnupfen/PyCharmConnector/releases)
2. **Close Revit**
3. Double-click the MSI and follow the wizard
4. Edit the config file(s) after install:

```
%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer\pythonserver.json
```

5. Install `revit-rpc` in your Python environment: `pip install revit-rpc`
6. Restart Revit

The MSI installs per-user (no administrator rights required) to:

```
%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer.addin
%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer\
```

Supported Revit versions: **2022, 2023, 2024, 2025, 2026**.

`pythonserver.json` is only created on first install — upgrades preserve your existing config.

### Uninstall

Use **Settings → Apps → Installed apps** and remove **Revit Python Server**, or run:

```powershell
msiexec /x RevitPythonServer.msi
```

---

## Building the MSI

Requires [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and the [.NET Framework 4.8 Developer Pack](https://dotnet.microsoft.com/download/dotnet-framework/net48). Revit does **not** need to be installed — API references are restored from NuGet. WiX is pulled automatically as a NuGet package.

```powershell
.\installer\build-msi.ps1
```

Output:

```
installer/dist/RevitPythonServer.msi
```

Upload `RevitPythonServer.msi` as a GitHub release asset so users can download it.

---

## Development build (without MSI)

For local development you can still build and deploy directly:

```powershell
dotnet build RevitPythonServer.csproj -c 2026
```

**Close Revit before building.** The post-build step copies output into the Revit add-ins folder and will fail if Revit has the DLL locked.

On success, files are copied to:

```
%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer\
%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer.addin
```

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

For Revit 2022–2024 (.NET Framework), use a `clr` attach configuration instead.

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
| Add-in not loading | `.addin` manifest missing from `%APPDATA%\Autodesk\Revit\Addins\{version}\` |

---

## Project structure

```
RevitPythonServer/
├── ExternalApplication.cs          # Revit entry point, event handlers, config loading
├── Python.cs                       # pythonnet setup and Revit context injection
├── PythonPathResolver.cs           # Resolves pythonPath to DLL + PYTHONHOME
├── Logger.cs                       # File-based error logging
├── pythonserver.json               # Local config template
├── RevitPythonServer.addin         # Revit manifest
├── RevitPythonServer.csproj        # Multi-version Revit build targets
└── installer/
    ├── Package.wxs                      # WiX installer definition
    ├── RevitVersionFragment.wxi         # Revit detection + layout
    ├── generate-binary-components.ps1   # Generates conditional binary components
    ├── RevitPythonServer.Installer.wixproj
    └── build-msi.ps1                    # Builds RevitPythonServer.msi into installer/dist/
```

---

## License

See repository license file for details.
