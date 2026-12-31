using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace RevitPythonServer;

/// <summary>
/// Zero-dependency NIST P-256 (<c>ES256</c>) cryptographic bundle signature verifier compatible
/// with both .NET Framework 4.8 and .NET 8 and interoperable with <c>revit_wire.signing</c>.
/// </summary>
internal sealed class BundleSignatureVerifier
{
    // ASN.1 DER SubjectPublicKeyInfo prefix for NIST P-256 uncompressed public keys (26 bytes)
    private static readonly byte[] SpkiP256Prefix =
    {
        0x30, 0x59, 0x30, 0x13, 0x06, 0x07, 0x2A, 0x86, 0x48, 0xCE, 0x3D, 0x02, 0x01,
        0x06, 0x08, 0x2A, 0x86, 0x48, 0xCE, 0x3D, 0x03, 0x01, 0x07, 0x03, 0x42, 0x00,
    };

    private readonly List<ECParameters> _trustedKeyParams = new();

    public BundleSignatureVerifier(IEnumerable<string>? trustedPublicKeys)
    {
        if (trustedPublicKeys == null)
        {
            return;
        }

        foreach (var rawKey in trustedPublicKeys)
        {
            if (string.IsNullOrWhiteSpace(rawKey))
            {
                continue;
            }

            try
            {
                var ecParams = ParsePublicKeyParameters(rawKey);
                _trustedKeyParams.Add(ecParams);
            }
            catch (Exception ex)
            {
                Logger.Error("Ignoring malformed NIST P-256 public key in security.trusted_public_keys.", ex);
            }
        }
    }

    public int KeyCount => _trustedKeyParams.Count;

    public bool Verify(byte[] canonicalBytes, string? signatureB64Url)
    {
        if (canonicalBytes == null || string.IsNullOrWhiteSpace(signatureB64Url) || _trustedKeyParams.Count == 0)
        {
            return false;
        }

        byte[] sigBytes;
        try
        {
            sigBytes = DecodeBase64OrBase64Url(signatureB64Url!);
        }
        catch
        {
            return false;
        }

        if (sigBytes.Length != 64)
        {
            return false;
        }

        foreach (var ecParams in _trustedKeyParams)
        {
            try
            {
                using var ecdsa = ECDsa.Create(ecParams);
                if (ecdsa == null)
                {
                    continue;
                }
#if NET8_0_OR_GREATER
                if (ecdsa.VerifyData(
                        canonicalBytes,
                        sigBytes,
                        HashAlgorithmName.SHA256,
                        DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
                {
                    return true;
                }
#else
                if (ecdsa.VerifyData(canonicalBytes, sigBytes, HashAlgorithmName.SHA256))
                {
                    return true;
                }
#endif
            }
            catch
            {
            }
        }

        return false;
    }

    public static ECParameters ParsePublicKeyParameters(string publicKeyText)
    {
        if (string.IsNullOrWhiteSpace(publicKeyText))
        {
            throw new ArgumentException("Public key string cannot be empty.", nameof(publicKeyText));
        }

        string trimmed = publicKeyText.Trim();
        byte[] raw = trimmed.Contains("-----BEGIN")
            ? DecodePemArmor(trimmed)
            : DecodeBase64OrBase64Url(trimmed);

        byte[] sec1;
        if (raw.Length == SpkiP256Prefix.Length + 65 && HasPrefix(raw, SpkiP256Prefix))
        {
            sec1 = new byte[65];
            Buffer.BlockCopy(raw, SpkiP256Prefix.Length, sec1, 0, 65);
        }
        else if (raw.Length == 65 && raw[0] == 0x04)
        {
            sec1 = raw;
        }
        else
        {
            throw new FormatException("Invalid NIST P-256 public key length or encoding.");
        }

        if (sec1[0] != 0x04)
        {
            throw new FormatException("Expected uncompressed SEC1 EC point (0x04 || X || Y).");
        }

        var x = new byte[32];
        var y = new byte[32];
        Buffer.BlockCopy(sec1, 1, x, 0, 32);
        Buffer.BlockCopy(sec1, 33, y, 0, 32);

        var parameters = new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = x, Y = y },
        };
        parameters.Validate();
        return parameters;
    }

    private static bool HasPrefix(byte[] buffer, byte[] prefix)
    {
        if (buffer.Length < prefix.Length) return false;
        for (int i = 0; i < prefix.Length; i++)
        {
            if (buffer[i] != prefix[i]) return false;
        }
        return true;
    }

    private static byte[] DecodePemArmor(string pem)
    {
        var sb = new StringBuilder();
        var lines = pem.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("-----", StringComparison.Ordinal))
            {
                continue;
            }
            sb.Append(trimmed);
        }

        return DecodeBase64OrBase64Url(sb.ToString());
    }

    public static byte[] DecodeBase64OrBase64Url(string text)
    {
        var sb = new StringBuilder(text.Length + 4);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (char.IsWhiteSpace(c)) continue;
            sb.Append(c switch
            {
                '-' => '+',
                '_' => '/',
                _ => c,
            });
        }

        int mod = sb.Length % 4;
        if (mod == 2) sb.Append("==");
        else if (mod == 3) sb.Append('=');
        else if (mod == 1) throw new FormatException("Invalid base64 length.");

        return Convert.FromBase64String(sb.ToString());
    }
}
