// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography.X509Certificates;
using Klacks.Distill.Api.Application.Options;
using Microsoft.AspNetCore.DataProtection;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// Configures the Data Protection key ring that encrypts stored mailbox passwords and LLM keys.
/// </summary>
public static class DataProtectionSetup
{
    public const string KeyRingPathKey = "Security:KeyRingPath";
    public const string CertificatePathKey = "Security:KeyRingCertificatePath";
    public const string CertificatePasswordKey = "Security:KeyRingCertificatePassword";

    private const string StartRefusedPrefix = "Distill does not start in the internet mode: ";
    private const string ProblemSeparator = " ";
    private const string ApplicationName = "Klacks.Distill";
    private const string KeyRingFolderName = "keyring";

    /// <summary>
    /// Registers the key ring in the folder from <c>Security:KeyRingPath</c>, or in the default folder below the local application data
    /// folder of the current user. With a certificate in <c>Security:KeyRingCertificatePath</c> (a PKCS#12 file with an RSA private key,
    /// its password in <c>Security:KeyRingCertificatePassword</c>) every key is encrypted with that certificate and read back with it, so a
    /// copy of the folder alone opens nothing. Without one, on Windows the keys are encrypted with DPAPI for the current user; on other
    /// systems the folder itself is the protection. The internet mode starts only with an explicit folder and a usable certificate, and
    /// never with a key in that folder that is not encrypted with a certificate (<see cref="KeyRingProtectionCheck"/>, fail closed).
    /// </summary>
    /// <param name="services">The service collection that receives Data Protection</param>
    /// <param name="configuration">Application configuration; supplies the key ring folder, the certificate and the deployment mode</param>
    public static IServiceCollection AddDistillDataProtection(this IServiceCollection services, IConfiguration configuration)
    {
        var configuredPath = configuration[KeyRingPathKey];
        var certificatePath = configuration[CertificatePathKey];
        var certificatePassword = configuration[CertificatePasswordKey];
        var deployment = configuration.GetSection(DeploymentOptions.SectionName).Get<DeploymentOptions>() ?? new DeploymentOptions();
        X509Certificate2? certificate = null;
        if (deployment.IsInternet)
        {
            var problems = KeyRingProtectionCheck.FindProblems(configuredPath, certificatePath, certificatePassword, out certificate);
            if (problems.Count > 0)
            {
                throw new InvalidOperationException(StartRefusedPrefix + string.Join(ProblemSeparator, problems));
            }
        }
        else if (!string.IsNullOrWhiteSpace(certificatePath))
        {
            certificate = KeyRingProtectionCheck.Load(certificatePath, certificatePassword)
                ?? throw new InvalidOperationException(KeyRingProtectionCheck.CertificateUnusableProblem);
        }

        var builder = services.AddDataProtection()
            .SetApplicationName(ApplicationName)
            .PersistKeysToFileSystem(new DirectoryInfo(ResolveKeyRingPath(configuredPath)));

        if (certificate is not null)
        {
            builder.ProtectKeysWithCertificate(certificate).UnprotectKeysWithAnyCertificate(certificate);
        }
        else if (OperatingSystem.IsWindows())
        {
            builder.ProtectKeysWithDpapi();
        }

        return services;
    }

    internal static string ResolveKeyRingPath(string? configuredPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            return configuredPath;
        }

        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localData))
        {
            throw new InvalidOperationException(
                $"The local application data folder is not available; set {KeyRingPathKey} to a folder outside the working copy.");
        }

        return Path.Combine(localData, ApplicationName, KeyRingFolderName);
    }
}
