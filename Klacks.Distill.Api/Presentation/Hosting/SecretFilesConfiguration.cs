// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// Reads secrets from a folder with one file per setting (the file name is the setting with "__" between its parts, for example
/// <c>ConnectionStrings__Default</c>), as a container gets them from a read-only mount. Off unless the environment variable
/// <see cref="DirectoryVariable"/> names a folder; a named folder that does not exist stops the start. Added last, so a file wins
/// over the environment. Values are never logged.
/// </summary>
public static class SecretFilesConfiguration
{
    public const string DirectoryVariable = "DISTILL_SECRETS_DIRECTORY";

    private const string MissingFolderMessage = DirectoryVariable + " names a folder that does not exist.";

    /// <param name="configuration">The configuration being built</param>
    /// <param name="directory">The folder; when null or blank, nothing is added</param>
    public static IConfigurationBuilder AddDistillSecretFiles(this IConfigurationBuilder configuration, string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return configuration;
        }

        if (!Directory.Exists(directory))
        {
            throw new InvalidOperationException(MissingFolderMessage);
        }

        return configuration.AddKeyPerFile(directory, optional: false, reloadOnChange: false);
    }

    /// <summary>Adds the folder named by <see cref="DirectoryVariable"/>, if any.</summary>
    /// <param name="configuration">The configuration being built</param>
    public static IConfigurationBuilder AddDistillSecretFiles(this IConfigurationBuilder configuration) =>
        configuration.AddDistillSecretFiles(Environment.GetEnvironmentVariable(DirectoryVariable));
}
