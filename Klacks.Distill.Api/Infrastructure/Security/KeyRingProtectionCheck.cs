// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// The key ring part of the start check of the internet mode (login design §10.1, §10.4, fail closed): the key ring folder must be
/// configured (a folder of the installation, never the default below the user profile), the certificate must be configured, readable
/// as PKCS#12 with its password, and hold an RSA private key, and no key file already in the folder may be stored without the encryption
/// of a certificate (a key written before, in the clear or with DPAPI, would stay readable from a copy of the folder). Every problem is
/// named; no text names the password or the content of a file.
/// </summary>
public static class KeyRingProtectionCheck
{
    public const string KeyRingPathMissingProblem =
        "Security:KeyRingPath must name the key ring folder of the installation in the internet mode.";
    public const string CertificateMissingProblem =
        "Security:KeyRingCertificatePath must name the PKCS#12 certificate that protects the key ring in the internet mode.";
    public const string CertificateUnusableProblem =
        "The key ring certificate (Security:KeyRingCertificatePath) cannot be read with its password, or holds no RSA private key.";
    public const string UnprotectedKeyProblem =
        "The key ring folder holds a key that is not encrypted with a certificate; move it out of the folder (the secrets it protects must then be entered again).";

    private const string KeyFilePattern = "key-*.xml";
    private const string CertificateDecryptorMarker = "EncryptedXmlDecryptor";

    /// <param name="keyRingPath">The configured key ring folder</param>
    /// <param name="certificatePath">The configured certificate file</param>
    /// <param name="certificatePassword">The password of the certificate file; empty or null for none</param>
    /// <param name="certificate">The loaded certificate; null when a problem is named about it</param>
    public static IReadOnlyList<string> FindProblems(
        string? keyRingPath, string? certificatePath, string? certificatePassword, out X509Certificate2? certificate)
    {
        var problems = new List<string>();
        certificate = null;
        if (string.IsNullOrWhiteSpace(keyRingPath))
        {
            problems.Add(KeyRingPathMissingProblem);
        }
        else if (HasUnprotectedKey(keyRingPath))
        {
            problems.Add(UnprotectedKeyProblem);
        }

        if (string.IsNullOrWhiteSpace(certificatePath))
        {
            problems.Add(CertificateMissingProblem);
        }
        else
        {
            certificate = Load(certificatePath, certificatePassword);
            if (certificate is null)
            {
                problems.Add(CertificateUnusableProblem);
            }
        }

        return problems;
    }

    /// <summary>Loads the certificate; null when the file is missing or unreadable, or holds no RSA private key.</summary>
    /// <param name="certificatePath">The certificate file (PKCS#12)</param>
    /// <param name="certificatePassword">Its password; empty or null for none</param>
    public static X509Certificate2? Load(string certificatePath, string? certificatePassword)
    {
        try
        {
            var certificate = X509CertificateLoader.LoadPkcs12FromFile(
                certificatePath, string.IsNullOrEmpty(certificatePassword) ? null : certificatePassword, X509KeyStorageFlags.EphemeralKeySet);
            using var key = certificate.GetRSAPrivateKey();
            if (key is not null)
            {
                return certificate;
            }

            certificate.Dispose();
            return null;
        }
        catch (Exception exception) when (exception is CryptographicException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static bool HasUnprotectedKey(string keyRingPath) =>
        Directory.Exists(keyRingPath)
        && Directory.EnumerateFiles(keyRingPath, KeyFilePattern)
            .Any(file => !File.ReadAllText(file).Contains(CertificateDecryptorMarker, StringComparison.Ordinal));
}
