# Changelog

All notable changes to **Revit Python Server** (`RevitPythonServer.msi`) are documented in this file.

## [1.1.0] - 2026-12-31

Adds **Autodesk Revit 2027** support, `.NET 8` `AssemblyLoadContext` isolation for `pythonnet`, outbound **`RevitHub` WebSocket client** mode for zero-inbound-port multi-user office deployments, C#-enforced per-call execution modes (`read` / `write` / `dry_run`) with non-blocking Revit warning capture, and admin-locked `%ProgramData%\revit-rpc\policy.json` + NIST P-256 (`ES256`) cryptographic bundle verification (paired with `revit-rpc==1.1.0` and `revit-wire==1.1.0`).

### Added
* **Autodesk Revit `2027` Target (`2022`–`2027`):**
  * Added `2027` (`.NET 10` / `net10.0-windows`) build configuration, CI verification, and WiX v5 MSI feature detection alongside `net48` (`2022`–`2024`) and `net8.0-windows` (`2025`–`2026`).
* **`.NET 8` / `.NET 10` `AssemblyLoadContext` Isolation (`PluginLoadContext`):**
  * Isolates `Python.Runtime.dll` (`pythonnet 3.1.0`) and `RuntimeHost` inside a dedicated `AssemblyLoadContext` on Revit `2025`–`2027` (and plugin-scoped `AssemblyResolve` on Revit `2022`–`2024`) to prevent assembly version conflicts with Dynamo or pyRevit.
* **Outbound WebSocket Hub Relay (`HubWebSocketClient` & `UserIdentityResolver`):**
  * Connects outbound (`wss://`) to a central `revit_rpc.hub.RevitHub` server with `Authorization: Bearer <token>` (or dynamic `hub.token_command` JWT helper), automatic `256 KiB` frame chunking, jittered exponential backoff reconnects, and zero-touch OS identity discovery (Active Directory / Entra ID UPN via `GetUserNameExW` + Windows 10/11 `CloudDomainJoin` registry fallback + `MachineGuid`).
* **C#-Enforced Transaction Modes & Enterprise Policy (`TransactionGuard`, `PolicyConfig`, `BundleSignatureVerifier`):**
  * Enforces per-call `read` / `write` / `dry_run` rollback guarantees, tracks net element additions/modifications/deletions (`DocumentChanged`), captures Revit warning descriptions + `ElementId`s without modal dialog deadlocks (`FailuresProcessing`), and supports optional `write_policy: "confirm"` user prompts.
  * Supports immutable `%ProgramData%\revit-rpc\policy.json` overlays (`server.enabled`, `security.allow_adhoc_exec`, `security.write_policy`, `security.package_policy`, `security.default_safeguard`) and zero-dependency `ECDsa` NIST P-256 (`ES256`) bundle signature verification.

## [1.0.0] - 2026-12-14

Initial stable `1.0.0` public release of **Revit Python Server**, the native desktop Revit add-in paired with **[`revire`](https://github.com/jonhoyer/revire)** (`revit-rpc==1.0.0` and `revit-wire==1.0.0`).

### Added
* **Multi-Version Revit Add-In (`2022`–`2026`):**
  * Targets `.NET Framework 4.8` (`net48`) for Revit `2022`–`2024` and `.NET 8` (`net8.0-windows`) for Revit `2025`–`2026`.
  * Hosts the `revit-rpc` HTTP/NDJSON server on Revit's main UI thread (`127.0.0.1:9001`, auto-incrementing across `9001..9010` for side-by-side Revit sessions) with hot-reloading `%LOCALAPPDATA%\revit-rpc\config.json` support and diagnostics in `%LOCALAPPDATA%\RevitPythonServer\RevitPythonServer.log`.
* **Self-Contained Embedded CPython `3.13.2` Runtime:**
  * Bundles an isolated Windows x64 embeddable CPython `3.13.2` runtime, Python.NET `3.1.0`, `revit-rpc==1.0.0`, and `revit-wire==1.0.0`—requiring no host Python installation, `PATH` edits, or manual configuration inside Revit.
* **Interactive Ribbon Safeguard (`Safeguard: ON` / `Safeguard: OFF`):**
  * Adds a **Revit RPC** panel to Revit's **Add-Ins** tab with a **Safeguard** toggle button, defaulting to **`Safeguard: ON`** on startup (wrapping every RPC call in an outer `TransactionGroup` that rolls back automatically while still returning `result`).
  * Disarming to **`Safeguard: OFF`** allows committed `Transaction`s to persist (assimilated into a single Undo step) while still rolling back atomically on unhandled exceptions, non-JSON results, or unclosed inner transactions.
* **Per-User WiX v5 MSI Installer (`RevitPythonServer.msi`):**
  * Installs per-user under `%APPDATA%\Autodesk\Revit\Addins\{version}\` without requiring administrator rights, detecting installed Revit versions (`2022`–`2026`) automatically.
  * Includes complete `LICENSE` and `THIRD_PARTY_NOTICES.md` documentation and automated GitHub Actions release builds (`.github/workflows/release.yml`) producing `RevitPythonServer.msi` + `RevitPythonServer.msi.sha256`.
