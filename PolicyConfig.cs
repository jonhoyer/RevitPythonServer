using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace RevitPythonServer;

/// <summary>
/// Immutable two-tier workstation configuration combining user-level
/// <c>%LOCALAPPDATA%\revit-rpc\config.json</c>, environment variables, and admin-locked
/// <c>%ProgramData%\revit-rpc\policy.json</c> (which takes strict precedence).
/// </summary>
internal sealed class PolicyConfig
{
    public sealed class ServerSection
    {
        public ServerSection(bool enabled, string bindHost, int port, string? token)
        {
            Enabled = enabled;
            BindHost = bindHost;
            Port = port;
            Token = token;
        }

        public bool Enabled { get; }
        public string BindHost { get; }
        public int Port { get; }
        public string? Token { get; }
    }

    public sealed class HubSection
    {
        public HubSection(
            bool enabled,
            string? url,
            string? token,
            string? tokenCommand,
            int reconnectMaxSeconds,
            int pingIntervalSeconds)
        {
            Enabled = enabled;
            Url = url;
            Token = token;
            TokenCommand = tokenCommand;
            ReconnectMaxSeconds = Math.Max(2, reconnectMaxSeconds);
            PingIntervalSeconds = Math.Max(5, pingIntervalSeconds);
        }

        public bool Enabled { get; }
        public string? Url { get; }
        public string? Token { get; }
        public string? TokenCommand { get; }
        public int ReconnectMaxSeconds { get; }
        public int PingIntervalSeconds { get; }
        public bool IsConfigured => Enabled && !string.IsNullOrWhiteSpace(Url);
    }

    public sealed class SecuritySection
    {
        public SecuritySection(
            bool allowAdhocExec,
            string writePolicy,
            string packagePolicy,
            bool? defaultSafeguard,
            IReadOnlyList<string> trustedPublicKeys)
        {
            AllowAdhocExec = allowAdhocExec;
            WritePolicy = NormalizeEnum(writePolicy, "allow", "allow", "confirm", "deny");
            PackagePolicy = NormalizeEnum(packagePolicy, "allow", "allow", "signed_only", "stdlib_only");
            DefaultSafeguard = defaultSafeguard;
            TrustedPublicKeys = trustedPublicKeys;
        }

        public bool AllowAdhocExec { get; }
        public string WritePolicy { get; }
        public string PackagePolicy { get; }
        public bool? DefaultSafeguard { get; }
        public IReadOnlyList<string> TrustedPublicKeys { get; }
        public bool RequireBundleSignatures =>
            TrustedPublicKeys.Count > 0 || string.Equals(PackagePolicy, "signed_only", StringComparison.OrdinalIgnoreCase);
    }

    public PolicyConfig(
        bool hasAdminPolicy,
        string? user,
        ServerSection server,
        HubSection hub,
        SecuritySection security)
    {
        HasAdminPolicy = hasAdminPolicy;
        User = user;
        Server = server;
        Hub = hub;
        Security = security;
    }

    public bool HasAdminPolicy { get; }
    public string? User { get; }
    public ServerSection Server { get; }
    public HubSection Hub { get; }
    public SecuritySection Security { get; }

    public bool IsSafeguardLocked =>
        HasAdminPolicy
        || !Security.AllowAdhocExec
        || Security.RequireBundleSignatures
        || !string.Equals(Security.WritePolicy, "allow", StringComparison.OrdinalIgnoreCase);

    public static string GetDefaultUserConfigPath()
    {
        var envOverride = Environment.GetEnvironmentVariable("REVIT_RPC_CONFIG_PATH");
        if (!string.IsNullOrWhiteSpace(envOverride))
        {
            return Path.GetFullPath(envOverride);
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            localAppData = Path.GetTempPath();
        }

        return Path.Combine(localAppData, "revit-rpc", "config.json");
    }

    public static string GetDefaultAdminPolicyPath()
    {
        var envOverride = Environment.GetEnvironmentVariable("REVIT_RPC_POLICY_PATH");
        if (!string.IsNullOrWhiteSpace(envOverride))
        {
            return Path.GetFullPath(envOverride);
        }

        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        if (string.IsNullOrWhiteSpace(programData))
        {
            programData = @"C:\ProgramData";
        }

        return Path.Combine(programData, "revit-rpc", "policy.json");
    }

    public static PolicyConfig Load(string? userConfigPath = null, string? adminPolicyPath = null)
    {
        var userPath = userConfigPath ?? GetDefaultUserConfigPath();
        var policyPath = adminPolicyPath ?? GetDefaultAdminPolicyPath();

        var userRoot = ReadJsonSafe(userPath, isAdminPolicy: false);
        var adminRoot = ReadJsonSafe(policyPath, isAdminPolicy: true);
        bool hasAdmin = adminRoot.Count > 0;

        var userSrv = GetSection(userRoot, "server");
        var adminSrv = GetSection(adminRoot, "server");
        var userHub = GetSection(userRoot, "hub");
        var adminHub = GetSection(adminRoot, "hub");
        var userSec = GetSection(userRoot, "security");
        var adminSec = GetSection(adminRoot, "security");

        // User identity override (admin policy -> env -> user config)
        string? resolvedUser = FirstNonEmpty(
            GetString(adminRoot, "user"),
            Environment.GetEnvironmentVariable("REVIT_RPC_USER"),
            GetString(userRoot, "user"));

        // Server section (with flat legacy config.json key compatibility)
        bool serverEnabled = GetBool(adminSrv, "enabled")
                             ?? GetBool(userSrv, "enabled")
                             ?? true;
        string bindHost = FirstNonEmpty(
                              GetString(adminSrv, "bind_host"),
                              GetString(adminRoot, "bind_host"),
                              Environment.GetEnvironmentVariable("REVIT_RPC_BIND_HOST"),
                              GetString(userSrv, "bind_host"),
                              GetString(userRoot, "bind_host"))
                          ?? "127.0.0.1";
        int port = GetInt(adminSrv, "port")
                   ?? GetInt(adminRoot, "port")
                   ?? ParseEnvInt("REVIT_RPC_PORT")
                   ?? GetInt(userSrv, "port")
                   ?? GetInt(userRoot, "port")
                   ?? 9001;
        string? serverToken = HasKey(adminSrv, "token")
            ? GetString(adminSrv, "token")
            : FirstNonEmpty(
                Environment.GetEnvironmentVariable("REVIT_RPC_TOKEN"),
                GetString(userSrv, "token"),
                GetString(userRoot, "token"));

        // Hub section
        string? hubUrl = FirstNonEmpty(
            GetString(adminHub, "url"),
            Environment.GetEnvironmentVariable("REVIT_RPC_HUB_URL"),
            GetString(userHub, "url"));
        bool hubEnabled = GetBool(adminHub, "enabled")
                          ?? ParseEnvBool("REVIT_RPC_HUB_ENABLED")
                          ?? GetBool(userHub, "enabled")
                          ?? !string.IsNullOrWhiteSpace(hubUrl);
        string? hubToken = HasKey(adminHub, "token")
            ? GetString(adminHub, "token")
            : FirstNonEmpty(
                Environment.GetEnvironmentVariable("REVIT_RPC_HUB_TOKEN"),
                GetString(userHub, "token"));
        string? hubTokenCmd = HasKey(adminHub, "token_command")
            ? GetString(adminHub, "token_command")
            : GetString(userHub, "token_command");
        int reconnectMax = GetInt(adminHub, "reconnect_max_seconds")
                           ?? GetInt(userHub, "reconnect_max_seconds")
                           ?? 30;
        int pingInterval = GetInt(adminHub, "ping_interval_seconds")
                           ?? GetInt(userHub, "ping_interval_seconds")
                           ?? 25;

        // Security section
        bool allowAdhoc = GetBool(adminSec, "allow_adhoc_exec")
                          ?? GetBool(userSec, "allow_adhoc_exec")
                          ?? true;
        string writePolicy = FirstNonEmpty(
                                 GetString(adminSec, "write_policy"),
                                 GetString(userSec, "write_policy"))
                             ?? "allow";
        string packagePolicy = FirstNonEmpty(
                                   GetString(adminSec, "package_policy"),
                                   GetString(userSec, "package_policy"))
                               ?? "allow";
        bool? defaultSafeguard = GetBool(adminSec, "default_safeguard")
                                 ?? GetBool(userSec, "default_safeguard");
        var trustedKeys = HasKey(adminSec, "trusted_public_keys")
            ? GetStringList(adminSec, "trusted_public_keys")
            : GetStringList(userSec, "trusted_public_keys");

        return new PolicyConfig(
            hasAdmin,
            resolvedUser,
            new ServerSection(serverEnabled, bindHost, port, serverToken),
            new HubSection(hubEnabled, hubUrl, hubToken, hubTokenCmd, reconnectMax, pingInterval),
            new SecuritySection(allowAdhoc, writePolicy, packagePolicy, defaultSafeguard, trustedKeys));
    }

    public Dictionary<string, object?> ToPolicyDictionary()
    {
        var keysList = new List<object?>(Security.TrustedPublicKeys.Count);
        foreach (var k in Security.TrustedPublicKeys)
        {
            keysList.Add(k);
        }

        return new Dictionary<string, object?>
        {
            ["server"] = new Dictionary<string, object?>
            {
                ["enabled"] = Server.Enabled,
                ["bind_host"] = Server.BindHost,
                ["port"] = Server.Port,
                ["token"] = Server.Token,
            },
            ["security"] = new Dictionary<string, object?>
            {
                ["allow_adhoc_exec"] = Security.AllowAdhocExec,
                ["write_policy"] = Security.WritePolicy,
                ["package_policy"] = Security.PackagePolicy,
                ["trusted_public_keys"] = keysList,
            },
        };
    }

    private static Dictionary<string, object?> ReadJsonSafe(string path, bool isAdminPolicy)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return new Dictionary<string, object?>(StringComparer.Ordinal);
        }

        try
        {
            var raw = File.ReadAllText(path);
            return JsonLite.ParseObject(raw);
        }
        catch (Exception ex)
        {
            if (isAdminPolicy)
            {
                Logger.Error($"Failed to parse admin policy file '{path}'; failing closed on security policy.", ex);
                // Fail closed when an admin policy.json file exists on disk but is corrupt
                return new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["server"] = new Dictionary<string, object?> { ["enabled"] = false },
                    ["security"] = new Dictionary<string, object?>
                    {
                        ["allow_adhoc_exec"] = false,
                        ["write_policy"] = "deny",
                        ["package_policy"] = "signed_only",
                        ["trusted_public_keys"] = new List<object?>(),
                    },
                };
            }

            Logger.Warning($"Could not parse user config file '{path}'; using defaults.", ex);
            return new Dictionary<string, object?>(StringComparer.Ordinal);
        }
    }

    private static Dictionary<string, object?> GetSection(Dictionary<string, object?> root, string name)
    {
        if (root.TryGetValue(name, out var val) && val is Dictionary<string, object?> sub)
        {
            return sub;
        }

        return new Dictionary<string, object?>(StringComparer.Ordinal);
    }

    private static bool HasKey(Dictionary<string, object?> dict, string key) => dict.ContainsKey(key);

    private static string? GetString(Dictionary<string, object?> dict, string key)
    {
        if (!dict.TryGetValue(key, out var val) || val == null)
        {
            return null;
        }

        var trimmed = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static bool? GetBool(Dictionary<string, object?> dict, string key)
    {
        if (!dict.TryGetValue(key, out var val) || val == null)
        {
            return null;
        }

        if (val is bool b) return b;
        var s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim().ToLowerInvariant();
        return s switch
        {
            "1" or "true" or "yes" or "on" => true,
            "0" or "false" or "no" or "off" => false,
            _ => null,
        };
    }

    private static int? GetInt(Dictionary<string, object?> dict, string key)
    {
        if (!dict.TryGetValue(key, out var val) || val == null)
        {
            return null;
        }

        if (val is long l) return (int)l;
        if (val is int i) return i;
        if (val is double d) return (int)d;
        var s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim();
        return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : null;
    }

    private static IReadOnlyList<string> GetStringList(Dictionary<string, object?> dict, string key)
    {
        var list = new List<string>();
        if (dict.TryGetValue(key, out var val) && val is IEnumerable<object?> items)
        {
            foreach (var item in items)
            {
                var s = Convert.ToString(item, CultureInfo.InvariantCulture)?.Trim();
                if (!string.IsNullOrEmpty(s))
                {
                    list.Add(s!);
                }
            }
        }

        return list;
    }

    private static int? ParseEnvInt(string envName)
    {
        var raw = Environment.GetEnvironmentVariable(envName);
        return int.TryParse(raw?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int val) ? val : null;
    }

    private static bool? ParseEnvBool(string envName)
    {
        var raw = Environment.GetEnvironmentVariable(envName)?.Trim().ToLowerInvariant();
        return raw switch
        {
            "1" or "true" or "yes" or "on" => true,
            "0" or "false" or "no" or "off" => false,
            _ => null,
        };
    }

    private static string? FirstNonEmpty(params string?[] candidates)
    {
        foreach (var c in candidates)
        {
            if (!string.IsNullOrWhiteSpace(c))
            {
                return c!.Trim();
            }
        }

        return null;
    }

    private static string NormalizeEnum(string? raw, string fallback, params string[] allowed)
    {
        var norm = (raw ?? string.Empty).Trim().ToLowerInvariant();
        foreach (var opt in allowed)
        {
            if (string.Equals(norm, opt, StringComparison.Ordinal))
            {
                return opt;
            }
        }

        return fallback;
    }
}
