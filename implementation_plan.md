# `RevitPythonServer` v1.0.0 Pre-Release Implementation Plan

This plan prepares `fireschnupfen/RevitPythonServer` for its public `v1.0.0` release alongside the three `revire` Python packages (`revit-wire`, `revit-rpc`, `revit-da-runner`).

> [!NOTE]
> **Current Baseline (`196f548` on `master`):**
> * **Obsolete `pythonserver.json` WiX components are already removed:** The 5 `pythonserver.json` components flagged during the earlier `revire` audit (which inspected commit `5f223cb`) were already removed from [installer/RevitVersionFragment.wxi](installer/RevitVersionFragment.wxi).
> * **Bundled CPython 3.13.2 architecture (`196f548`):** Instead of resolving a system `python` on `PATH`, the add-in now bundles an isolated Windows x64 embeddable CPython `3.13.2` runtime + `revit-rpc` directly inside `%APPDATA%\Autodesk\Revit\Addins\{2022..2026}\RevitPythonServer\python\`. End users can install `RevitPythonServer.msi` and start Revit immediately without configuring a host Python installation; external clients (`Python >= 3.10`) connect over HTTP and automatically stage ABI-matched wheels for Revit's Python `3.13` via `/info`.
> * **Multi-version Revit build & Safeguard UI:** Builds against `Nice3point.Revit.Api.*` for Revit `2022`–`2024` (`net48`) and Revit `2025`–`2026` (`net8.0-windows`), with the **Revit RPC → Safeguard: ON/OFF** ribbon toggle wired into `revit_rpc.start_background_server(..., safeguard_checker: ...)`.

---

## Issue 1 — Fail-Safe Bundled Python Provisioning & Clean Uninstall
* **Affected Files:**
  * [installer/prepare-python.ps1](installer/prepare-python.ps1)
  * [installer/generate-binary-components.ps1](installer/generate-binary-components.ps1)
  * [RevitPythonServer.csproj](RevitPythonServer.csproj#L90-L96)
* **Problems:**
  1. **Silent broken MSI when `pip install revit-rpc` fails:** In [prepare-python.ps1](installer/prepare-python.ps1#L83-L86), if `pip install revit-rpc` returns a non-zero exit code (for example, before `revit-rpc` is published to PyPI or during a network drop), the script prints `Write-Warning` and **exits `0`**. `build-msi.ps1` then produces a `RevitPythonServer.msi` that lacks `revit_rpc` and fails on Revit startup (`ModuleNotFoundError: No module named 'revit_rpc'`).
  2. **Unverified download & unpinned package version:** `python-3.13.2-embed-amd64.zip` is downloaded without SHA-256 verification, and `revit-rpc` is installed unpinned instead of matching the release version (`1.0.0`).
  3. **No local wheel option for pre-release RC testing:** Because `revit-rpc==1.0.0` is not on PyPI until release day, `prepare-python.ps1` needs a `-WheelSourceDir` parameter so release-candidate MSIs can be built and tested against locally built `revire/dist` wheels before publishing to PyPI.
  4. **Orphaned `__pycache__` folders on MSI uninstall:** `generate-binary-components.ps1` excludes `__pycache__`, so when Revit first imports `revit_rpc` and `revit_wire`, Python writes untracked `.pyc` files into `%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer\python\Lib\site-packages\`. Windows Installer then leaves orphaned directories behind on `msiexec /x` uninstall.
  5. **Duplicate MSBuild target:** `<Target Name="PrepareBundledPython" ...>` is duplicated twice identically in [RevitPythonServer.csproj](RevitPythonServer.csproj#L90-L96).
* **Exact Fix:**
  1. In `installer/prepare-python.ps1`:
     * Add `[string] $RevitRpcVersion = "1.0.0"` and `[string] $WheelSourceDir = ""`.
     * Verify the downloaded `python-3.13.2-embed-amd64.zip` against its official SHA-256 checksum (`1e803610b140cbf69dfa2ceaaeb39651bef75a239c381289e827c30862a27b93`) and throw on mismatch.
     * When `$WheelSourceDir` is provided, install `revit-wire==$RevitRpcVersion` and `revit-rpc==$RevitRpcVersion` with `--no-index` and `--find-links` pointing to `$WheelSourceDir` (and its `revit-wire` / `revit-rpc` subdirectories); otherwise install `revit-rpc==$RevitRpcVersion` from PyPI.
     * **Throw immediately** if `pip install` fails (`$LASTEXITCODE -ne 0`), and run a mandatory post-install smoke check after uninstalling `pip`:
       ```powershell
       & $PythonExe -B -c "import revit_rpc, revit_wire; assert revit_rpc.__version__ == '$RevitRpcVersion', revit_rpc.__version__"
       ```
     * Pre-compile bytecode for bundled packages during `prepare-python.ps1` (`& $PythonExe -m compileall -q $SitePackagesDir`) and include those `.pyc` files in `generate-binary-components.ps1` (instead of stripping `__pycache__`), or set `sys.dont_write_bytecode = True` during bundled startup, so every file under `python\` is tracked by Windows Installer and removed cleanly on uninstall.
  2. Remove the duplicate `PrepareBundledPython` `<Target>` in `RevitPythonServer.csproj`.

**Acceptance:** Running `prepare-python.ps1` with an unreachable package source fails non-zero instead of succeeding silently. Building with `-WheelSourceDir ..\revire\dist` embeds `revit-rpc 1.0.0` + `revit-wire 1.0.0`, verifies SHA-256, and `msiexec /x` removes `%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer` completely even after running Revit.

---

## Issue 2 — C# Python Engine Hygiene, Shutdown Safety, & Startup Diagnostics
* **Affected Files:**
  * [Python.cs](Python.cs)
  * [ExternalApplication.cs](ExternalApplication.cs)
  * [Logger.cs](Logger.cs)
  * [RevitPythonServer.csproj](RevitPythonServer.csproj#L78-L82)
* **Problems:**
  1. **Process-wide `PYTHONHOME` pollution:** `Python.Setup()` sets `Environment.SetEnvironmentVariable("PYTHONHOME", environment.PythonHome)` on `Revit.exe` and never restores the prior value after `PythonEngine.Initialize()`. Other Python hosts inside Revit (pyRevit CPython, Dynamo, Rhino.Inside) or child tools inheriting `Revit.exe`'s environment can break with `init_fs_encoding` errors.
  2. **Missing `.NET 8` `NoopFormatter`, `_isInitialized` guard, and explicit CLR assembly references:**
     * `Python.Setup()` does not set `RuntimeData.FormatterType = typeof(NoopFormatter)`, which is required by `pythonnet` 3.1.0 on `.NET 8` (Revit 2025/2026) to avoid `BinaryFormatter` `NotSupportedException` errors (already implemented in `revire`'s `OmniScript`).
     * `Python.Setup()` lacks an `if (_isInitialized) return;` guard and does not explicitly register `clr.AddReference("RevitAPI")` and `clr.AddReference("RevitAPIUI")` inside `using (Py.GIL())` prior to `Py.Import("revit_rpc")`.
  3. **Shutdown crash risk when closing Revit without opening a document:** `revit_rpc` hooks `UIApplication.ApplicationClosing` to stop `_httpd`, but if `ExternalApplication.OnShutdown` runs while the background `_serve` thread is still polling its socket, `PythonEngine.Shutdown()` in `pythonnet` 3.1.0 can trigger an access violation on process exit.
  4. **Ignored `start_background_server` return value:** In `revit-rpc` `1.0.0`, `start_background_server(...)` returns `False` when binding fails across all candidate ports (`9001–9010`). `ExternalApplication.cs` ignores this boolean, leaving the user with no log error or dialog if the server failed to bind.
  5. **Legacy `PyCharmConnector` naming & log path:** `Logger.cs` writes `PyCharmConnector.log` directly into the MSI-installed `PluginFolder` (preventing clean folder removal on uninstall), and `ExternalApplication.cs` still says `"Failed to initialize Python Connector"`.
  6. **Unused `Newtonsoft.Json` dependency:** `RevitPythonServer.csproj` still references `Newtonsoft.Json` `13.0.3` from when `pythonserver.json` existed. Shipping an unused `Newtonsoft.Json.dll` in Revit `2022`–`2024` (`net48`) creates unnecessary assembly-version conflict risk with Revit's host `Newtonsoft.Json.dll`.
* **Exact Fix:**
  1. In `Python.cs`:
     * Add an internal `NoopFormatter : IFormatter` class (matching `OmniScript/NoopFormatter.cs`) and set `RuntimeData.FormatterType = typeof(NoopFormatter);` before `PythonEngine.Initialize()`.
     * Guard `Setup()` with `if (_isInitialized) return;`.
     * Save `prevPythonHome` and `prevPythonPath` before setting `PYTHONHOME` / clearing `PYTHONPATH`, and restore both in a `finally` block immediately after `PythonEngine.Initialize()`.
     * Inside `using (Py.GIL())`, import `clr` and call `clr.AddReference("RevitAPI"); clr.AddReference("RevitAPIUI");`.
  2. In `ExternalApplication.cs`:
     * Check `bool started = (bool)revit_rpc.start_background_server(uiapp, safeguard_checker: safeguardChecker);`. If `!started`, log an error and show a `TaskDialog` pointing to `RevitPythonServer.log`.
     * In `OnShutdown`, before calling `Python.Dispose()`, invoke `revit_rpc.server._cleanup_server()` inside `using (Py.GIL())` (wrapped in `try/catch`) so the HTTP listener thread is stopped cleanly before `PythonEngine.Shutdown()`.
     * Replace `"Python Connector"` messages with `"Revit Python Server"` and add a descriptive tooltip (`btnData.LongDescription` / `ToolTip`) on the `Safeguard: ON/OFF` ribbon button explaining transaction rollback vs. persistence.
  3. In `Logger.cs`:
     * Write logs to `%LOCALAPPDATA%\RevitPythonServer\RevitPythonServer.log` (creating the directory automatically) instead of `PyCharmConnector.log` inside `PluginFolder`.
  4. In `RevitPythonServer.csproj`:
     * Remove `<PackageReference Include="Newtonsoft.Json" Version="13.0.3" />`.

**Acceptance:** All 5 Revit target configurations (`2022`–`2026`) compile with 0 warnings and 0 errors without `Newtonsoft.Json`. After Revit starts, `os.environ.get("PYTHONHOME")` in the Revit process is unset/restored, `from Autodesk.Revit.DB import ...` and `from Autodesk.Revit.UI import ...` succeed immediately, logs write to `%LOCALAPPDATA%\RevitPythonServer\RevitPythonServer.log`, and Revit closes cleanly from both an open model and the empty Home screen.

---

## Issue 3 — Deterministic Release MSI Build, `.pdb` Stripping, Versioning, & Repo Hygiene
* **Affected Files:**
  * [installer/build-msi.ps1](installer/build-msi.ps1)
  * [installer/generate-binary-components.ps1](installer/generate-binary-components.ps1)
  * [RevitPythonServer.csproj](RevitPythonServer.csproj#L50-L62)
  * [installer/RevitPythonServer.Installer.wixproj](installer/RevitPythonServer.Installer.wixproj#L13-L15)
  * [.gitignore](.gitignore)
  * `installer/dist/RevitPythonServer.msi` *(remove from Git tracking)*
* **Problems:**
  1. **Stale binaries packaged into MSI:** `build-msi.ps1` only runs `Build-AddIn $version` when `bin\$version\RevitPythonServer.dll` does not exist (`if (-not (Test-AddInBuildOutput $version))`). Any C# code change made after an initial build is silently omitted from subsequent `build-msi.ps1` runs!
  2. **Debug symbols & unoptimized code in Release MSI:** `RevitPythonServer.csproj` sets `<DebugSymbols>true</DebugSymbols>` and `<DebugType>full</DebugType>` unconditionally without `<Optimize>true</Optimize>` on the `2022`–`2026` configurations, and `generate-binary-components.ps1` ships `.pdb` files (containing local developer paths `C:\Users\hoyer\...`) inside the MSI.
  3. **Version mismatch (`1.0.0.1` vs `1.0.0`):** Both `RevitPythonServer.csproj` and `RevitPythonServer.Installer.wixproj` declare version `1.0.0.1` instead of `1.0.0`.
  4. **Stale binary MSI committed to Git & old remote URL:** A 1.41 MB pre-bundled `installer/dist/RevitPythonServer.msi` is tracked in Git, and `origin` still points to `https://github.com/fireschnupfen/PyCharmConnector.git`.
* **Exact Fix:**
  1. Update `installer/build-msi.ps1` to accept optional `-WheelSourceDir` and `-RevitRpcVersion "1.0.0"`, clean `bin\2022`..`bin\2026`, pass `-Force` (or version check) to `prepare-python.ps1`, and **unconditionally** execute `dotnet build` for all 5 Revit versions (`2022`–`2026`).
  2. In `RevitPythonServer.csproj`, enable `<Optimize>true</Optimize>`, `<DebugSymbols>false</DebugSymbols>`, and `<DebugType>none</DebugType>` when `'$(Configuration)' != 'Debug'`, and keep full symbols only for `'$(Configuration)' == 'Debug'`.
  3. In `installer/generate-binary-components.ps1`, package `.dll` files only (exclude `.pdb`).
  4. Set `<Version>1.0.0</Version>` in `RevitPythonServer.csproj` and `InstallerVersion=1.0.0` in `RevitPythonServer.Installer.wixproj`.
  5. Remove `installer/dist/RevitPythonServer.msi` from Git (`git rm --cached installer/dist/RevitPythonServer.msi`), add `installer/dist/` to `.gitignore`, and rename/repoint the GitHub repository to `https://github.com/fireschnupfen/RevitPythonServer.git`.

**Acceptance:** Editing a `.cs` file and re-running `.\installer\build-msi.ps1` always recompiles all 5 targets (`2022`–`2026`) and produces `RevitPythonServer.msi` (`1.0.0`) with zero `.pdb` components and clean `git status`.

---

## Issue 4 — MIT `LICENSE` & `THIRD_PARTY_NOTICES.md` for Bundled Redistributables
* **Affected Files:**
  * `LICENSE` *(new)*
  * `THIRD_PARTY_NOTICES.md` *(new)*
  * [installer/generate-binary-components.ps1](installer/generate-binary-components.ps1)
* **Problems:**
  1. [README.md](README.md#L280) states *"See repository license file for details"*, but no `LICENSE` file exists in the repository.
  2. `RevitPythonServer.msi` redistributes CPython `3.13.2` (PSF License v2), `pythonnet` (`Python.Runtime.dll` `3.1.0` — MIT), Microsoft `.NET` support assemblies (`System.Reflection.Metadata`, `System.Collections.Immutable`, `System.Memory`, `System.Buffers`, `System.Numerics.Vectors`, `System.Runtime.CompilerServices.Unsafe` — MIT), and `revit-rpc` / `revit-wire` (MIT) without a consolidated third-party notices file.
* **Exact Fix:**
  1. Add root `LICENSE` (MIT License, `Copyright (c) 2026 Jonas Hoyer`, matching `revire`).
  2. Add root `THIRD_PARTY_NOTICES.md` documenting exact versions, copyrights, and full license texts for:
     * CPython `3.13.2` embeddable runtime (PSF License Agreement v2; also preserved at `python\LICENSE.txt`)
     * Python.NET `3.1.0` (`Python.Runtime.dll` — MIT License)
     * Microsoft .NET Libraries (`System.Reflection.Metadata` `10.0.2`, `System.Collections.Immutable` `10.0.2`, `System.Memory`, `System.Buffers`, `System.Numerics.Vectors`, `System.Runtime.CompilerServices.Unsafe` — MIT License)
     * `revit-rpc` & `revit-wire` `1.0.0` (MIT License — Jonas Hoyer)
  3. Update `installer/generate-binary-components.ps1` to include `LICENSE` and `THIRD_PARTY_NOTICES.md` in each `Revit{version}PluginFolder` alongside `python\LICENSE.txt`.

**Acceptance:** Inspecting the installed `%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer\` directory confirms `LICENSE`, `THIRD_PARTY_NOTICES.md`, and `python\LICENSE.txt` are present and match every shipped binary.

---

## Issue 5 — Rewrite `README.md` for `v1.0.0` & Align Paired `revire` Quick-Start Note
* **Affected Files:**
  * [README.md](README.md)
  * *(Paired 2-line update in `revire`: `README.md`, `packages/revit-rpc/README.md`, and `RELEASE_1.0_WALKTHROUGH.md`)*
* **Problems:**
  1. `RevitPythonServer/README.md` still points to `fireschnupfen/PyCharmConnector/releases/latest`, instructs users to manually edit the removed `pythonserver.json` (`pythonPath`, `host`, `port`), states Python `3.9`, omits the **Safeguard: ON/OFF** ribbon button, and uses removed pre-1.0 `@revit` decorator and `wall_proxy` examples.
  2. In `revire`, the desktop quick-start currently tells MSI users to install `revit-rpc` into a global x64 Python on `PATH` (based on commit `5f223cb`), whereas `RevitPythonServer.msi` (`196f548`) already bundles Python `3.13` + `revit-rpc` inside Revit — meaning users only need `pip install revit-rpc` in whatever client `.venv` or terminal they run commands from!
* **Exact Fix:**
  1. Rewrite [README.md](README.md) cleanly around the actual `1.0.0` workflow:
     * **Overview:** Zero-config native Revit `2022`–`2026` add-in hosting [revit-rpc](https://pypi.org/project/revit-rpc/) (`revire`) with an isolated embedded CPython `3.13` runtime and interactive **Safeguard** ribbon control.
     * **Installation:** Download `RevitPythonServer.msi` from `https://github.com/fireschnupfen/RevitPythonServer/releases/latest`, close Revit, run the per-user installer (no admin required), reopen Revit. No host Python setup or JSON config file needed.
     * **Client Quick Start:** In any Python `>= 3.10` environment (`.venv`, `uv`, Poetry, or global), run `pip install revit-rpc`, check `revit-rpc status`, evaluate `revit-rpc -c "doc.Title"`, and run scripts/packages/GitHub repos (`revit-rpc my_script.py`).
     * **Transaction Safeguard (`Safeguard: ON` / `Safeguard: OFF`):** Explain the **Revit RPC** ribbon panel toggle — armed (`ON`) by default so scripts and AI coding agents can safely query or prototype edits with automatic outer `TransactionGroup` rollback; toggle `OFF` when you want committed `Transaction` edits persisted to the open model.
     * **Built-in Globals & Configuration:** Table of portable globals (`doc`, `app`, `files`) + desktop UI globals (`uidoc`, `view`, `selection`, `__revit__`), server/client config via `revit-rpc config` (`port`, `bind_host`, `token`), log location (`%LOCALAPPDATA%\RevitPythonServer\RevitPythonServer.log`), uninstall command, and links to [fireschnupfen/revire](https://github.com/fireschnupfen/revire) and [SPEC.md](https://github.com/fireschnupfen/revire/blob/master/SPEC.md).
  2. Update the MSI quick-start note in `revire`'s `README.md`, `packages/revit-rpc/README.md`, and `RELEASE_1.0_WALKTHROUGH.md` to drop the obsolete "install `revit-rpc` into Revit's `PATH` Python" step for MSI users (keeping it only under Option B `pyRevit` if applicable).

---

## Issue 6 — GitHub Actions CI & Automated MSI Release Workflow
* **Affected Files:**
  * `.github/workflows/ci.yml` *(new)*
  * `.github/workflows/release.yml` *(new)*
* **Exact Fix:**
  1. **`.github/workflows/ci.yml`** (`push` to `master`/`main` and `pull_request` on `windows-latest`):
     * Sets up `.NET 8 SDK` (which includes MSBuild support for targeting `net48` via `Microsoft.NETFramework.ReferenceAssemblies` pulled by the SDK + `net8.0-windows`).
     * Compiles all 5 Revit configurations (`2022`, `2023`, `2024`, `2025`, `2026`) with `-p:SkipRevitAddinsCopy=true -p:SkipPreparePython=true` to verify zero compile errors across `.NET Framework 4.8` and `.NET 8`.
  2. **`.github/workflows/release.yml`** (`release: types: [published]` + `workflow_dispatch` dry-run on `windows-latest`):
     * On `release` events, asserts `RELEASE_TAG.lstrip('v')` matches `<Version>` in `RevitPythonServer.csproj` and `InstallerVersion` in `RevitPythonServer.Installer.wixproj`.
     * Runs `./installer/build-msi.ps1 -RevitRpcVersion $ver` (downloading CPython `3.13.2` with SHA-256 check, installing `revit-rpc==$ver` from PyPI, building all 5 Revit targets, and building `installer/dist/RevitPythonServer.msi` via WiX v5).
     * Verifies `RevitPythonServer.msi` size (`> 10 MB`), verifies `python/Lib/site-packages/revit_rpc` and `THIRD_PARTY_NOTICES.md` exist, verifies zero `.pdb` files were staged, generates `RevitPythonServer.msi.sha256`, and uploads both as workflow artifacts.
     * Gated on `if: github.event_name == 'release'`, attaches `RevitPythonServer.msi` and `RevitPythonServer.msi.sha256` directly to the GitHub Release (`softprops/action-gh-release@v2` or `gh release upload`).

---

## Coordinated v1.0.0 Release Sequence (`revire` + `RevitPythonServer`)

Because `RevitPythonServer.msi` bundles `revit-rpc==1.0.0` inside its embedded Python environment, use the following exact sequence so there is no chicken-and-egg dependency gap:

1. **Implement Issues 1–6** in `RevitPythonServer` (plus the 2-line MSI quick-start simplification in `revire`).
2. **Local Release-Candidate Sign-Off (Before Publishing Anything):**
   * Build the 6 `revire` `1.0.0` distributions locally into `..\revire\dist`.
   * Build the RC installer locally from those wheels:
     ```powershell
     .\installer\build-msi.ps1 -WheelSourceDir ..\revire\dist -RevitRpcVersion 1.0.0
     ```
   * Uninstall any previous `RevitPythonServer` build, install `installer\dist\RevitPythonServer.msi`, launch Revit, click the **Safeguard: ON/OFF** ribbon button once to verify UI toggle wiring, and run `python -m pytest -m revit -v` from `revire`.
   * Test `msiexec /x installer\dist\RevitPythonServer.msi` and confirm `%APPDATA%\Autodesk\Revit\Addins\{version}\RevitPythonServer` is removed cleanly with no leftover `__pycache__` or `.log` files.
3. **Publish `revire` `v1.0.0` to GitHub & PyPI First:**
   * Register the 3 PyPI Pending Trusted Publishers, run `publish.yml` `workflow_dispatch` dry-run, switch `fireschnupfen/revire` to **Public**, and publish GitHub Release `v1.0.0` so `revit-wire==1.0.0`, `revit-rpc==1.0.0`, and `revit-da-runner==1.0.0` are live on PyPI.
4. **Publish `RevitPythonServer` `v1.0.0` on GitHub:**
   * Rename/push `fireschnupfen/RevitPythonServer` and switch it to **Public**.
   * Run `release.yml` via `workflow_dispatch` dry-run to confirm it pulls `revit-rpc==1.0.0` cleanly from live PyPI and builds `RevitPythonServer.msi`.
   * Create and publish GitHub Release `v1.0.0` on `fireschnupfen/RevitPythonServer` — `release.yml` builds and attaches `RevitPythonServer.msi` (+ `.sha256`) automatically, making `https://github.com/fireschnupfen/RevitPythonServer/releases` live.
