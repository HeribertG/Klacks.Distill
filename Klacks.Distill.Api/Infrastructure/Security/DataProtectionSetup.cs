// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.DataProtection;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// Configures the Data Protection key ring that encrypts stored mailbox passwords and LLM keys.
/// </summary>
public static class DataProtectionSetup
{
    public const string KeyRingPathKey = "Security:KeyRingPath";

    private const string ApplicationName = "Klacks.Distill";
    private const string KeyRingFolderName = "keyring";

    /// <summary>
    /// Registers the key ring in the folder from <c>Security:KeyRingPath</c>, or in the default folder below the
    /// local application data folder of the current user. On Windows the keys are additionally encrypted with DPAPI
    /// for the current user; on other systems the folder itself is the protection, so it must be readable by the
    /// owner only.
    /// </summary>
    /// <param name="services">The service collection that receives Data Protection</param>
    /// <param name="configuration">Application configuration; supplies the optional key ring folder</param>
    public static IServiceCollection AddDistillDataProtection(this IServiceCollection services, IConfiguration configuration)
    {
        var builder = services.AddDataProtection()
            .SetApplicationName(ApplicationName)
            .PersistKeysToFileSystem(new DirectoryInfo(ResolveKeyRingPath(configuration[KeyRingPathKey])));

        if (OperatingSystem.IsWindows())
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
