// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Architecture;

internal static class RepositoryPaths
{
    private const string ApiProjectFolder = "Klacks.Distill.Api";
    private const string FakeHelperProjectFolder = "Klacks.Distill.FakeHelper";
    private const string UiProjectFolder = "Klacks.Distill.Ui";
    private const string ExtensionProjectFolder = "Klacks.Distill.Extension";
    private static readonly string[] ExcludedSegments = ["bin", "obj", "Migrations"];

    internal static string ApiRoot()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, ApiProjectFolder)))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            throw new InvalidOperationException("Repository root not found above the test directory.");
        }

        return Path.Combine(directory.FullName, ApiProjectFolder);
    }

    internal static string ExtensionRoot() => Path.Combine(Path.GetDirectoryName(ApiRoot())!, ExtensionProjectFolder);

    internal static string UiRoot() => Path.Combine(Path.GetDirectoryName(ApiRoot())!, UiProjectFolder);

    internal static IEnumerable<string> ApiSourceFiles() => SourceFiles(ApiRoot());

    internal static IEnumerable<string> FakeHelperSourceFiles() =>
        SourceFiles(Path.Combine(Path.GetDirectoryName(ApiRoot())!, FakeHelperProjectFolder));

    internal static string UiI18nFile(string language) =>
        Path.Combine(Path.GetDirectoryName(ApiRoot())!, UiProjectFolder, "src", "assets", "i18n", language + ".json");

    internal static string UiAppFile(params string[] parts) =>
        Path.Combine([Path.GetDirectoryName(ApiRoot())!, UiProjectFolder, "src", "app", .. parts]);

    internal static string ShippedSettingsFile() => Path.Combine(ApiRoot(), "appsettings.json");

    internal static IEnumerable<string> KnowledgeFiles() =>
        Directory.EnumerateFiles(Path.Combine(ApiRoot(), "Application", "Assistant", "Knowledge"), "*.md");

    internal static IEnumerable<string> PlaybookFiles()
    {
        var folder = Path.Combine(ApiRoot(), "Application", "SetupPlaybooks", "Files");
        return Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.json") : [];
    }

    private static IEnumerable<string> SourceFiles(string root) =>
        Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path
                .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(segment => ExcludedSegments.Contains(segment)));

    internal static string Relative(string path) => Path.GetRelativePath(ApiRoot(), path);
}
