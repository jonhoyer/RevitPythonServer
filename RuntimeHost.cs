using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.Text;

namespace RevitPythonServer;

/// <summary>
/// Runtime bridge invoked inside the isolated <c>PluginLoadContext</c> on .NET 8 (Revit 2025–2027)
/// or directly on .NET Framework 4.8 (Revit 2022–2024). Owns <see cref="Python"/> engine lifetime,
/// <see cref="PolicyConfig"/>, <see cref="TransactionGuard"/>, <see cref="BundleSignatureVerifier"/>,
/// and <see cref="HubWebSocketClient"/>.
/// </summary>
internal static class RuntimeHost
{
    private static PolicyConfig? _policy;
    private static HubWebSocketClient? _hubClient;

    public static void Initialize(
        UIApplication uiapp,
        Func<bool> isSafeguardEnabled,
        Action<bool> applyDefaultSafeguard)
    {
        var policy = PolicyConfig.Load();
        _policy = policy;

        if (policy.Security.DefaultSafeguard.HasValue)
        {
            applyDefaultSafeguard(policy.Security.DefaultSafeguard.Value);
        }

        var identity = UserIdentityResolver.Resolve(policy);
        var signatureVerifier = new BundleSignatureVerifier(policy.Security.TrustedPublicKeys);

        var resolvedPython = PythonPathResolver.Resolve();
        Logger.Info(
            $"Starting Revit Python Server using Python at '{resolvedPython.PythonHome}' ({resolvedPython.PythonDll}) " +
            $"[http.enabled={policy.Server.Enabled}, hub.enabled={policy.Hub.IsConfigured}, " +
            $"allow_adhoc={policy.Security.AllowAdhocExec}, write_policy={policy.Security.WritePolicy}, " +
            $"package_policy={policy.Security.PackagePolicy}, trusted_keys={signatureVerifier.KeyCount}].");

        Python.Setup(resolvedPython);

        var hubClient = policy.Hub.IsConfigured ? new HubWebSocketClient(policy, identity) : null;
        _hubClient = hubClient;

        bool started;
        using (Py.GIL())
        {
            using dynamic pyJson = Py.Import("json");
            using dynamic revitRpc = Py.Import("revit_rpc");

            string policyJson = JsonLite.Serialize(policy.ToPolicyDictionary());
            using PyObject pyPolicy = pyJson.loads(policyJson);

            Func<UIApplication, Document?, string?, string?, PyObject, PyObject> executionGuard =
                (guardUiApp, guardDoc, mode, label, pyCallable) =>
                    TransactionGuard.ExecuteGuarded(
                        guardUiApp,
                        guardDoc,
                        mode,
                        label,
                        pyCallable,
                        policy,
                        isSafeguardEnabled);

            Func<PyObject, string, bool>? pySigVerifier = null;
            if (policy.Security.RequireBundleSignatures)
            {
                pySigVerifier = (canonicalPyObj, sigB64Url) =>
                {
                    byte[] canonicalBytes = ExtractPythonBytes(canonicalPyObj);
                    return signatureVerifier.Verify(canonicalBytes, sigB64Url);
                };
            }

            Action<PyObject>? pyStateListener = null;
            if (hubClient != null)
            {
                pyStateListener = _ => hubClient.NotifyStateChanged();
            }

            started = (bool)revitRpc.start_background_server(
                uiapp,
                safeguard_checker: isSafeguardEnabled,
                policy: pyPolicy,
                execution_guard: executionGuard,
                signature_verifier: (object?)pySigVerifier,
                state_listener: (object?)pyStateListener,
                lock_safeguard: policy.IsSafeguardLocked);
        }

        if (!started)
        {
            Logger.Error($"Revit Python Server failed to start RPC bridge. Log file: '{Logger.LogFilePath}'.");
            if (policy.Server.Enabled)
            {
                TaskDialog.Show(
                    "Revit Python Server",
                    $"Revit Python Server could not start the background RPC listener (candidate ports {policy.Server.Port}–{policy.Server.Port + 9} may already be in use).{Environment.NewLine}{Environment.NewLine}See log file for details:{Environment.NewLine}{Logger.LogFilePath}");
            }
            return;
        }

        hubClient?.Start();
    }

    public static void NotifySafeguardToggled()
    {
        _hubClient?.NotifyStateChanged();
    }

    public static void Shutdown()
    {
        try
        {
            _hubClient?.Dispose();
            _hubClient = null;
        }
        catch (Exception hubEx)
        {
            Logger.Warning("Non-fatal error closing RevitHub WebSocket client during shutdown.", hubEx);
        }

        if (Python.IsInitialized)
        {
            try
            {
                using (Py.GIL())
                {
                    using dynamic serverModule = Py.Import("revit_rpc.server");
                    serverModule._cleanup_server();
                }
            }
            catch (Exception cleanupEx)
            {
                Logger.Warning("Non-fatal error stopping revit_rpc background server during shutdown.", cleanupEx);
            }
        }

        Python.Dispose();
    }

    private static byte[] ExtractPythonBytes(PyObject pyBytesObj)
    {
        if (pyBytesObj.AsManagedObject(typeof(byte[])) is byte[] directBytes)
        {
            return directBytes;
        }

        using var latin1Arg = new PyString("latin1");
        using PyObject decoded = pyBytesObj.InvokeMethod("decode", latin1Arg);
        string text = decoded.As<string>();
        return Encoding.GetEncoding("ISO-8859-1").GetBytes(text);
    }
}
