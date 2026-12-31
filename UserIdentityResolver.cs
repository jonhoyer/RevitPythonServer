using Microsoft.Win32;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace RevitPythonServer;

internal sealed class ResolvedUserIdentity
{
    public ResolvedUserIdentity(string userEmail, string windowsUser, string machineName, string machineId)
    {
        UserEmail = userEmail;
        WindowsUser = windowsUser;
        MachineName = machineName;
        MachineId = machineId;
    }

    public string UserEmail { get; }
    public string WindowsUser { get; }
    public string MachineName { get; }
    public string MachineId { get; }
}

/// <summary>
/// Resolves OS user UPN/email (Active Directory, hybrid Entra ID, or pure Windows 10/11
/// Entra CloudDomainJoin) and stable physical machine identifier (<c>MachineGuid</c>).
/// </summary>
internal static class UserIdentityResolver
{
    private const int ExtendedNameUserPrincipal = 8;

    [DllImport("secur32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool GetUserNameExW(int nameFormat, StringBuilder nameBuffer, ref uint size);

    public static ResolvedUserIdentity Resolve(PolicyConfig policy)
    {
        string userName = SafeRead(() => Environment.UserName) ?? "unknown";
        string domain = SafeRead(() => Environment.UserDomainName) ?? string.Empty;
        string windowsUser = string.IsNullOrWhiteSpace(domain) ? userName : $"{domain}\\{userName}";
        string machineName = SafeRead(() => Environment.MachineName) ?? "unknown";

        string userEmail = ResolveUserEmail(policy, userName);
        string machineId = ResolveMachineId();

        return new ResolvedUserIdentity(userEmail, windowsUser, machineName, machineId);
    }

    private static string ResolveUserEmail(PolicyConfig policy, string fallbackUserName)
    {
        if (!string.IsNullOrWhiteSpace(policy.User))
        {
            return policy.User!.Trim();
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            var upn = TryGetWin32UserPrincipalName();
            if (!string.IsNullOrWhiteSpace(upn) && upn!.IndexOf('@') > 0)
            {
                return upn;
            }

            var entraEmail = TryGetEntraCloudDomainJoinEmail();
            if (!string.IsNullOrWhiteSpace(entraEmail) && entraEmail!.IndexOf('@') > 0)
            {
                return entraEmail;
            }
        }

        return fallbackUserName;
    }

    private static string? TryGetWin32UserPrincipalName()
    {
        try
        {
            uint size = 260;
            var sb = new StringBuilder((int)size);
            if (GetUserNameExW(ExtendedNameUserPrincipal, sb, ref size))
            {
                return sb.ToString().Trim();
            }

            if (size > 260 && size <= 4096)
            {
                sb = new StringBuilder((int)size);
                if (GetUserNameExW(ExtendedNameUserPrincipal, sb, ref size))
                {
                    return sb.ToString().Trim();
                }
            }
        }
        catch
        {
        }

        return null;
    }

    private static string? TryGetEntraCloudDomainJoinEmail()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return null;
        }

        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var joinInfo = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CloudDomainJoin\JoinInfo");
            if (joinInfo == null)
            {
                return null;
            }

            foreach (var subKeyName in joinInfo.GetSubKeyNames())
            {
                using var sub = joinInfo.OpenSubKey(subKeyName);
                var email = sub?.GetValue("UserEmail") as string;
                if (!string.IsNullOrWhiteSpace(email) && email!.IndexOf('@') > 0)
                {
                    return email.Trim();
                }
            }
        }
        catch
        {
        }

        return null;
    }

    private static string ResolveMachineId()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                using var cryptoKey = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
                var machineGuid = cryptoKey?.GetValue("MachineGuid") as string;
                if (!string.IsNullOrWhiteSpace(machineGuid))
                {
                    return machineGuid!.Trim().ToLowerInvariant();
                }
            }
            catch
            {
            }
        }

        try
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(localAppData))
            {
                localAppData = Path.GetTempPath();
            }

            var folder = Path.Combine(localAppData, "revit-rpc");
            Directory.CreateDirectory(folder);
            var idPath = Path.Combine(folder, "machine_id");
            if (File.Exists(idPath))
            {
                var existing = File.ReadAllText(idPath).Trim();
                if (!string.IsNullOrWhiteSpace(existing))
                {
                    return existing.ToLowerInvariant();
                }
            }

            var generated = Guid.NewGuid().ToString("D").ToLowerInvariant();
            File.WriteAllText(idPath, generated);
            return generated;
        }
        catch
        {
            return Guid.NewGuid().ToString("D").ToLowerInvariant();
        }
    }

    private static string? SafeRead(Func<string> getter)
    {
        try
        {
            return getter();
        }
        catch
        {
            return null;
        }
    }
}
