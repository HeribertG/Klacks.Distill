// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The company-server image: every base image is pinned by digest, the final stage runs as the unprivileged user "app", no build
/// argument or environment variable carries a secret, the Go image matches the toolchain pinned in go.mod, and the build context
/// leaves out secrets, local settings and build output.
/// </summary>
[TestFixture]
public partial class CompanyServerImageGuardTests
{
    private static string RepositoryRoot() => Path.GetDirectoryName(RepositoryPaths.ApiRoot())!;

    private static string Dockerfile() =>
        File.ReadAllText(Path.Combine(RepositoryRoot(), "company-server", "docker", "Dockerfile")).Replace("\r\n", "\n");

    [Test]
    public void Every_base_image_is_pinned_by_digest()
    {
        var unpinned = Dockerfile().Split('\n')
            .Where(line => line.StartsWith("FROM ", StringComparison.Ordinal) && !line.StartsWith("FROM scratch", StringComparison.Ordinal))
            .Where(line => !DigestPattern().IsMatch(line))
            .ToList();

        unpinned.ShouldBeEmpty();
    }

    [Test]
    public void The_final_stage_runs_as_app_and_never_switches_back_to_root()
    {
        var text = Dockerfile();
        var finalStage = text[text.LastIndexOf("\nFROM ", StringComparison.Ordinal)..];

        finalStage.ShouldContain("\nUSER app\n");
        finalStage.ShouldNotContain("USER root");
        finalStage.ShouldNotContain("USER 0");
    }

    [Test]
    public void No_build_argument_or_environment_variable_names_a_secret()
    {
        var offenders = Dockerfile().Split('\n')
            .Where(line => line.StartsWith("ARG ", StringComparison.Ordinal) || line.StartsWith("ENV ", StringComparison.Ordinal))
            .Where(line => SecretNamePattern().IsMatch(line))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_go_image_matches_the_toolchain_of_the_helpers()
    {
        var goMod = File.ReadAllText(Path.Combine(RepositoryRoot(), "Klacks.Distill.Helpers", "go.mod")).Replace("\r\n", "\n");
        var toolchain = ToolchainPattern().Match(goMod).Groups["version"].Value;

        toolchain.ShouldNotBeNullOrEmpty();
        Dockerfile().ShouldContain($"FROM golang:{toolchain}-");
    }

    [TestCase("**/appsettings.Development.json")]
    [TestCase("**/*.pfx")]
    [TestCase("**/*.env")]
    [TestCase("**/bin")]
    [TestCase("**/obj")]
    [TestCase("**/node_modules")]
    [TestCase(".git")]
    public void The_build_context_leaves_out(string pattern) =>
        File.ReadAllText(Path.Combine(RepositoryRoot(), "company-server", "docker", "Dockerfile.dockerignore"))
            .Split('\n').Select(line => line.Trim()).ShouldContain(pattern);

    [GeneratedRegex(@"@sha256:[0-9a-f]{64}(\s|$)")]
    private static partial Regex DigestPattern();

    [GeneratedRegex(@"(?i)(password|secret|api_?key|token|connectionstrings)")]
    private static partial Regex SecretNamePattern();

    [GeneratedRegex(@"^toolchain go(?<version>\d+\.\d+\.\d+)\s*$", RegexOptions.Multiline)]
    private static partial Regex ToolchainPattern();
}
