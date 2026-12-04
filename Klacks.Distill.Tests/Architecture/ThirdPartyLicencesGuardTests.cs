// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The catalogue shown on the page "Licences of the components used" (<c>third-party-licences.json</c>) stays in step with
/// the dependencies: every NuGet package the Api references (with its version; the design-time package excepted, it is not
/// shipped) is listed in the part "server", and every npm package of the UI in the part "web". Only direct references are checked; the
/// transitive packages and the Go modules of the helper programs rely on the generator. A failure means: run
/// <c>node scripts/generate-third-party-licences.mjs</c> and commit the files.
/// </summary>
[TestFixture]
public partial class ThirdPartyLicencesGuardTests
{
    private const string DesignTimePackage = "Microsoft.EntityFrameworkCore.Design";

    private static string RepositoryRoot() => Path.GetDirectoryName(RepositoryPaths.ApiRoot())!;

    private static HashSet<(string Name, string Version)> Components(string part)
    {
        var path = Path.Combine(RepositoryRoot(), "Klacks.Distill.Ui", "src", "assets", "licences", "third-party-licences.json");
        using var catalogue = JsonDocument.Parse(File.ReadAllText(path));
        return catalogue.RootElement.GetProperty("sections").EnumerateArray()
            .Single(section => section.GetProperty("key").GetString() == part)
            .GetProperty("components").EnumerateArray()
            .Select(component => (component.GetProperty("name").GetString()!, component.GetProperty("version").GetString()!))
            .ToHashSet();
    }

    [Test]
    public void Every_shipped_NuGet_package_is_listed_with_its_version()
    {
        var project = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), "Klacks.Distill.Api.csproj"));
        var server = Components("server");

        var references = PackageReference().Matches(project);
        references.Count.ShouldBeGreaterThan(0);

        var missing = references
            .Select(match => (Name: match.Groups["name"].Value, Version: match.Groups["version"].Value.Trim('[', ']')))
            .Where(package => package.Name != DesignTimePackage)
            .Where(package => !server.Contains((package.Name, package.Version)))
            .Select(package => $"{package.Name} {package.Version}")
            .ToList();

        missing.ShouldBeEmpty();
    }

    [Test]
    public void Every_npm_package_of_the_ui_is_listed()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "Klacks.Distill.Ui", "package.json")));
        var web = Components("web").Select(component => component.Name).ToHashSet();

        var missing = manifest.RootElement.GetProperty("dependencies").EnumerateObject()
            .Select(dependency => dependency.Name)
            .Where(name => !web.Contains(name))
            .ToList();

        missing.ShouldBeEmpty();
    }

    [GeneratedRegex("<PackageReference Include=\"(?<name>[^\"]+)\" Version=\"(?<version>[^\"]+)\"")]
    private static partial Regex PackageReference();
}
