// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// Decides whether a configured web UI folder would hand out the application's configuration: the folder is the content root, contains
/// the content root, or holds an <c>appsettings*.json</c> file anywhere below it. Such a folder is never served.
/// </summary>
public static class UiRootSafety
{
    private const string ConfigurationFilePattern = "appsettings*.json";

    public static bool ExposesConfiguration(string uiRoot, string contentRoot)
    {
        var root = Normalize(uiRoot);
        var content = Normalize(contentRoot);
        return content.StartsWith(root, PathComparison) || HoldsConfigurationFile(root);
    }

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static string Normalize(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + Path.DirectorySeparatorChar;

    private static bool HoldsConfigurationFile(string root) =>
        Directory.Exists(root)
        && Directory.EnumerateFiles(
            root, ConfigurationFilePattern, new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Any();
}
