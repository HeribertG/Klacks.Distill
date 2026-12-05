// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Writes a self-signed certificate for the key ring of a test (PKCS#12, RSA, made at run time, never checked in), the shape
/// <c>deploy/create-keyring-certificate.sh</c> makes on a server.
/// </summary>
internal static class TestKeyRingCertificate
{
    internal const string FileName = "keyring-certificate.pfx";

    private const string Subject = "CN=Distill key ring test";
    private const int KeySizeBits = 2048;
    private const int ValidDays = 30;

    /// <param name="folder">The folder that receives the file; created when missing</param>
    /// <param name="password">The password of the file; null for none</param>
    /// <param name="withPrivateKey">False writes the certificate without its private key</param>
    /// <returns>The path of the file</returns>
    internal static string Write(string folder, string? password = null, bool withPrivateKey = true)
    {
        Directory.CreateDirectory(folder);
        using var key = RSA.Create(KeySizeBits);
        var request = new CertificateRequest(Subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(ValidDays));
        var path = Path.Combine(folder, FileName);
        var bytes = withPrivateKey
            ? certificate.Export(X509ContentType.Pfx, password)
            : X509CertificateLoader.LoadCertificate(certificate.RawData).Export(X509ContentType.Pfx, password);
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
