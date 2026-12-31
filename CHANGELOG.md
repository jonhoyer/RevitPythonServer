# Changelog

All notable changes to **Revit Python Server** (`RevitPythonServer.msi`) are documented in this file.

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
