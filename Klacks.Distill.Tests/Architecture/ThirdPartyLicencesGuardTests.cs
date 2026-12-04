// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The licence files shown in the dialog "Licences of the components used" stay in step with the dependencies: every NuGet
/// package the Api references (with its version; the design-time package excepted, it is not shipped) is listed in
/// <c>server.txt</c>, and every npm package of the UI is listed in <c>web.txt</c>. Only direct references are checked; the
/// transitive packages and the Go modules of the helper programs rely on the generator. A failure means: run
/// <c>node scripts/generate-third-party-licences.mjs</c> and commit the files.
/// </summary>
[TestFixture]
public partial class ThirdPartyLicencesGuardTests
{
    private const string DesignTimePackage = "Microsoft.EntityFrameworkCore.Design";

    private static string RepositoryRoot() => Path.GetDirectoryName(RepositoryPaths.ApiRoot())!;

    private static string LicenceFile(string name) =>
        File.ReadAllText(Path.Combine(RepositoryRoot(), "Klacks.Distill.Ui", "src", "assets", "licences", name)).Replace("\r\n", "\n");

    [Test]
    public void Every_shipped_NuGet_package_is_listed_with_its_version()
    {
        var project = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), "Klacks.Distill.Api.csproj"));
        var server = LicenceFile("server.txt");

        var references = PackageReference().Matches(project);
        references.Count.ShouldBeGreaterThan(0);

        var missing = references
            .Select(match => (Name: match.Groups["name"].Value, Version: match.Groups["version"].Value.Trim('[', ']')))
            .Where(package => package.Name != DesignTimePackage)
            .Where(package => !server.Contains($"Package: {package.Name}\nVersion: {package.Version}\n", StringComparison.Ordinal))
            .Select(package => $"{package.Name} {package.Version}")
            .ToList();

        missing.ShouldBeEmpty();
    }

    [Test]
    public void Every_npm_package_of_the_ui_is_listed()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "Klacks.Distill.Ui", "package.json")));
        var web = LicenceFile("web.txt");

        var missing = manifest.RootElement.GetProperty("dependencies").EnumerateObject()
            .Select(dependency => dependency.Name)
            .Where(name => !web.Contains($"Package: {name}\n", StringComparison.Ordinal))
            .ToList();

        missing.ShouldBeEmpty();
    }

    [GeneratedRegex("<PackageReference Include=\"(?<name>[^\"]+)\" Version=\"(?<version>[^\"]+)\"")]
    private static partial Regex PackageReference();
}
