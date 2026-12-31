# Revit Python Server

**Revit Python Server** is a zero-config native Autodesk Revit (`2022`–`2027`) add-in that hosts [`revit-rpc`](https://pypi.org/project/revit-rpc/) (part of [`revire`](https://github.com/jonhoyer/revire)) inside Revit using an isolated embedded **CPython 3.13** runtime, an interactive **Safeguard** ribbon control, and an optional outbound **WebSocket Hub** client for multi-user office & AI platform deployments.

It turns any open Revit session into a live Python RPC endpoint—allowing terminals, IDEs (VS Code, Cursor, PyCharm), automated `pytest` suites, central `RevitHub` orchestrators, and AI coding agents to run plain Python scripts (`.py`), multi-file packages (`__main__.py`), and GitHub / Forgejo repositories directly on Revit's main UI thread. Scripts follow the shared [`revire` Runtime Contract (`SPEC.md`)](https://github.com/jonhoyer/revire/blob/master/SPEC.md), meaning the exact same Python code runs live on desktop Revit (`revit-rpc`) and headless in the cloud on APS Design Automation (`revit-da-runner`).

---

## Installation

1. Download **`RevitPythonServer.msi`** from **[GitHub Releases](https://github.com/jonhoyer/RevitPythonServer/releases/latest)**.
2. **Close Autodesk Revit** if it is currently running.
3. Run `RevitPythonServer.msi` and complete the installer wizard.
4. Reopen Revit.

### What the Installer Does
* **Per-user, no admin rights required:** Detects which supported Revit versions (`2022`, `2023`, `2024`, `2025`, `2026`, and `2027`) are installed on your machine and deploys the add-in only for those versions under:
  ```text
  %APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer.addin
  %APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer\
  ```
* **Self-contained, isolated Python runtime:** Bundles an isolated Windows x64 embeddable CPython `3.13.2` runtime with `revit-rpc` pre-installed (and loads `Python.Runtime.dll` inside an isolated `.NET 8` `AssemblyLoadContext` on Revit `2025`–`2027` so it coexists cleanly alongside Dynamo and pyRevit). **No host Python installation, `PATH` edits, or JSON configuration file are required.**

### Uninstall

Remove **Revit Python Server** from Windows **Settings → Apps → Installed apps**, or run:

```powershell
msiexec /x RevitPythonServer.msi
```

---

## Client Quick Start

In **any** Python `>= 3.10` environment on your machine (a project `.venv`, `uv`, Poetry, Conda, or global Python—your client Python version does **not** need to match Revit's embedded Python `3.13`):

```powershell
pip install revit-rpc
```

With Revit open, verify connectivity and run commands from your terminal:

```powershell
# Discover active Revit sessions across ports 9001..9010
revit-rpc status

# Evaluate an inline Python expression inside Revit
revit-rpc -c "doc.Title"

# Run a local Python script or package directory (forwarding CLI flags to sys.argv)
revit-rpc count_walls.py --category OST_Walls

# Run a GitHub repository or pytest suite directly inside live Revit
revit-rpc "https://github.com/owner/repo"
revit-rpc -m pytest tests/
```

> **Automatic Cross-Version Dependency Staging:** When you pass third-party packages via `-d` (or `pyproject.toml` / `requirements.txt`), `revit-rpc` queries Revit's `/info` endpoint (`CPython 3.13`, `win_amd64`) and stages ABI-matched wheels automatically—even if your local client runs Python `3.10`, `3.11`, or `3.12`.

### Writing Scripts (`SPEC.md` Contract)

Scripts require **no decorators or runner-specific imports**. Revit globals (`doc`, `app`, `files`, etc.) are injected automatically into `builtins`, `sys.argv` / `argparse` works natively, and assigning a JSON-serialisable value to `result` returns structured data to the caller:

```python
# count_walls.py
import argparse
import Autodesk.Revit.DB as DB

parser = argparse.ArgumentParser()
parser.add_argument("--category", default="OST_Walls")
args = parser.parse_args()

bic = getattr(DB.BuiltInCategory, args.category)
count = (
    DB.FilteredElementCollector(doc)
    .OfCategory(bic)
    .WhereElementIsNotElementType()
    .GetElementCount()
)

print(f"{doc.Title}: {count} elements in {args.category}")
result = {"title": doc.Title, "category": args.category, "count": count}
```

To modify the model, open and commit a standard Revit `Transaction` (and toggle **Safeguard: OFF** on the ribbon when you want edits persisted):

```python
# set_project_issue_date.py
from Autodesk.Revit.DB import Transaction

tx = Transaction(doc, "Update Project Issue Date")
tx.Start()
doc.ProjectInformation.IssueDate = "2026-12-07"
tx.Commit()

result = {"issue_date": doc.ProjectInformation.IssueDate}
```

---

## Transaction Safeguard (`Safeguard: ON` / `Safeguard: OFF`)

Revit Python Server adds a **Revit RPC** panel to Revit's **Add-Ins** ribbon tab containing the **Safeguard** toggle button:

* **`Safeguard: ON` (Default on Revit startup):** Armed read-only rollback mode. Every incoming RPC execution runs inside an outer `TransactionGroup` that is **automatically rolled back** (`TransactionStatus.RolledBack`) right before returning `result`. Scripts, tests, and AI coding agents can safely query your model—or even prototype write `Transaction`s—without altering the open `.rvt` document.
* **`Safeguard: OFF`:** Click the ribbon button to disarm the safeguard when you want committed `Transaction`s to persist in the active Revit model (assimilated into a single Undo step).
* **Atomic Failure Protection:** Even when `Safeguard: OFF`, if a script raises an unhandled exception, assigns a non-JSON-serialisable `result`, or leaves an inner `Transaction` unclosed (`doc.IsModifiable == True`), the outer `TransactionGroup` is automatically rolled back so partial edits never corrupt the model.

---

## Built-in Globals

Before each execution, `revit-rpc` populates Python's `builtins` with the [`SPEC.md`](https://github.com/fireschnupfen/revire/blob/master/SPEC.md) globals:

### Portable Globals (Available in both `revit-rpc` and `revit-da-runner`)

| Name | Type | Description |
| :--- | :--- | :--- |
| `doc` | `Autodesk.Revit.DB.Document` \| `None` | Active Revit `Document` (`None` if no model is open). |
| `app` | `Autodesk.Revit.ApplicationServices.Application` | Underlying Revit `Application` service. |
| `files` | `dict[str, str]` | Mapping of user-staged auxiliary input filenames to their local paths on the Revit host (`{}` when none staged). |

### Desktop UI Globals (`revit-rpc` Live Session Only)

| Name | Type | Description |
| :--- | :--- | :--- |
| `uidoc` | `Autodesk.Revit.UI.UIDocument` \| `None` | Active `UIDocument` in desktop Revit. |
| `view` | `Autodesk.Revit.DB.View` \| `None` | Active view (`doc.ActiveView`) in desktop Revit. |
| `selection` | `list[Autodesk.Revit.DB.Element]` | Elements currently selected in the Revit UI. |
| `__revit__` | `Autodesk.Revit.UI.UIApplication` | Legacy compatibility alias for the host `UIApplication` (prefer `doc` and `app` in portable scripts). |

---

## Configuration & Diagnostics

Revit Python Server works out of the box on `127.0.0.1:9001` (automatically incrementing across ports `9001..9010` when multiple Revit instances run side by side).

### `revit-rpc config`

Optional client and server settings live in `%LOCALAPPDATA%\revit-rpc\config.json` and hot-reload inside running Revit sessions within ~1 second:

```powershell
# Inspect or reset configuration
revit-rpc config show
revit-rpc config reset

# Change base port (default: 9001)
revit-rpc config set port 9001

# Configure authenticated non-loopback binding (e.g. Tailscale / LAN IP)
# Note: Non-loopback bind_host strictly requires a Bearer token; without one, the server stays on 127.0.0.1.
revit-rpc config set token "<strong-secret>"
revit-rpc config set bind_host 100.64.1.25

# Target a specific Revit session when multiple instances are open (by port, Revit year, or document title)
revit-rpc --target 2026 -c "doc.Title"
```

| Key | Scope | Default | Description |
| :--- | :--- | :--- | :--- |
| `port` | Server & Client | `9001` | Base TCP port (`9001..9010` auto-discovery when multiple Revit instances are open). |
| `bind_host` | Server | `127.0.0.1` | Local network interface the Revit RPC server binds to (requires `token` if non-loopback). |
| `host` | Client | `127.0.0.1` | Target hostname or IP address for `revit-rpc` client commands. |
| `token` | Server & Client | *(unset)* | Shared Bearer token for HTTP authentication (mandatory for non-loopback `bind_host`). |

### Enterprise Policy & Outbound Hub Mode (`policy.json`)

For multi-user office or AI platform deployments with zero inbound firewall ports on workstations, administrators can deploy `%ProgramData%\revit-rpc\policy.json` (which overrides user `config.json` settings):

```json
{
  "server": { "enabled": false },
  "hub": {
    "enabled": true,
    "url": "wss://revit-hub.office.internal/ws",
    "token": "<256-bit-shared-secret>"
  },
  "security": {
    "allow_adhoc_exec": false,
    "write_policy": "allow",
    "package_policy": "signed_only",
    "default_safeguard": false,
    "trusted_public_keys": ["<base64url_es256_p256_public_key>"]
  }
}
```

When `hub.url` is configured, `RevitPythonServer` initiates a persistent outbound `wss://` connection on Revit startup, authenticates with `Authorization: Bearer <token>` (or dynamic `hub.token_command` stdout), and pushes live `session_state` frames containing the signed-in user's Active Directory / Entra ID email (`UPN`) and `MachineGuid`.

### Startup & Runtime Logs

Add-in startup and Python engine diagnostics are written to:

```text
%LOCALAPPDATA%\RevitPythonServer\RevitPythonServer.log
```

---

## Building from Source

Building requires the **.NET 10 SDK** on Windows (which compiles `.NET Framework 4.8` for `2022`–`2024`, `.NET 8` for `2025`–`2026`, and `.NET 10` for `2027`; Revit API references and the WiX v5 SDK are restored automatically from NuGet with no local Revit installation required):

```powershell
# Build all 6 Revit configurations (2022–2027), bundle CPython 3.13.2 + revit-rpc, and produce installer\dist\RevitPythonServer.msi
.\installer\build-msi.ps1

# Optional: build against locally built revire wheels before publishing to PyPI
.\installer\build-msi.ps1 -WheelSourceDir ..\revire\dist -RevitRpcVersion 1.1.0
```

---

## Related Projects & Documentation

* **[`jonhoyer/revire`](https://github.com/jonhoyer/revire):** Monorepo for [`revit-rpc`](https://pypi.org/project/revit-rpc/), [`revit-da-runner`](https://pypi.org/project/revit-da-runner/), [`revit-wire`](https://pypi.org/project/revit-wire/), and [`aps-wire`](https://pypi.org/project/aps-wire/).
* **[`SPEC.md`](https://github.com/jonhoyer/revire/blob/master/SPEC.md):** Canonical Revit Script Runtime Contract shared between live desktop Revit and cloud Design Automation.

---

## License

Released under the [MIT License](LICENSE). See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for bundled third-party software notices (CPython `3.13.2`, Python.NET `3.1.0`, Microsoft `.NET` libraries, and `revit-rpc` / `revit-wire`).
