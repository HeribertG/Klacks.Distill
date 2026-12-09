// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Infrastructure.Vault;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Where the packed vault extension is found: the default path relative to the content root (where the release puts it), an absolute
/// path as it is, and nothing when no file lies there or the path is empty.
/// </summary>
[TestFixture]
public class VaultExtensionPackageTests
{
    private string _root = null!;

    [SetUp]
    public void SetUp() => _root = Directory.CreateTempSubdirectory("distill-content-root-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    [Test]
    public void The_default_path_is_resolved_against_the_content_root()
    {
        var expected = Path.Combine(_root, VaultExtensionOptions.DefaultZipPath);
        Directory.CreateDirectory(Path.GetDirectoryName(expected)!);
        File.WriteAllBytes(expected, [1]);

        Package(new VaultExtensionOptions()).FindPath().ShouldBe(Path.GetFullPath(expected));
    }

    [Test]
    public void An_absolute_path_is_taken_as_it_is()
    {
        var elsewhere = Directory.CreateTempSubdirectory("distill-package-").FullName;
        try
        {
            var file = Path.Combine(elsewhere, "extension.zip");
            File.WriteAllBytes(file, [1]);

            Package(new VaultExtensionOptions { ZipPath = file }).FindPath().ShouldBe(file);
        }
        finally
        {
            Directory.Delete(elsewhere, recursive: true);
        }
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase(VaultExtensionOptions.DefaultZipPath)]
    public void Nothing_is_found_without_a_file_or_without_a_path(string zipPath)
    {
        Package(new VaultExtensionOptions { ZipPath = zipPath }).FindPath().ShouldBeNull();
    }

    private VaultExtensionPackage Package(VaultExtensionOptions options) =>
        new(Options.Create(options), new HostingEnvironment { ContentRootPath = _root });
}
