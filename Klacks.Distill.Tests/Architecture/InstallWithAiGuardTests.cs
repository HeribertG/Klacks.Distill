// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// INSTALL-WITH-AI.md teaches an AI assistant how to install Distill. These tests keep it from going stale: every repository path,
/// server command, script flag and distill-instance subcommand it names exists (<see cref="InstallGuideReferenceChecker"/>), AGENTS.md
/// and the README point to it, and the release archive carries it.
/// </summary>
[TestFixture]
public class InstallWithAiGuardTests
{
    private const string GuideFile = "INSTALL-WITH-AI.md";
    private const int MinimumPaths = 10;
    private const int MinimumCommands = 8;
    private const int MinimumFlags = 15;
    private const int PlantedMistakes = 7;

    private static string RepositoryRoot() => Path.GetDirectoryName(RepositoryPaths.ApiRoot())!;

    private static string Full(string relative) => Path.Combine([RepositoryRoot(), .. relative.Split('/')]);

    private static bool Exists(string relative) => File.Exists(Full(relative)) || Directory.Exists(Full(relative));

    private static string? Read(string relative) => File.Exists(Full(relative)) ? File.ReadAllText(Full(relative)) : null;

    [Test]
    public void Every_path_command_and_flag_of_the_guide_exists()
    {
        var result = InstallGuideReferenceChecker.Check(Read(GuideFile)!, Exists, Read);

        result.Problems.ShouldBeEmpty();
        result.CheckedPaths.ShouldBeGreaterThanOrEqualTo(MinimumPaths);
        result.CheckedCommands.ShouldBeGreaterThanOrEqualTo(MinimumCommands);
        result.CheckedFlags.ShouldBeGreaterThanOrEqualTo(MinimumFlags);
    }

    [Test]
    public void The_checker_reports_what_does_not_exist()
    {
        const string guide = """
            Run `bash deploy/no-such-script.sh`, then `distill-no-such-command`.
            `pwsh deploy/deploy.ps1 -NoSuchFlag -HideSetupLink` and `distill-reset-owner --no-such-flag`.
            `distill-instance no-such-subcommand anna` and `pwsh .\deploy\deploy.ps1 -Ref origin/main`.
            See [the guide](docs/no-such-guide.md).
            """;

        var problems = InstallGuideReferenceChecker.Check(guide, Exists, Read).Problems;

        problems.ShouldContain("Path deploy/no-such-script.sh does not exist.");
        problems.ShouldContain("Path docs/no-such-guide.md does not exist.");
        problems.ShouldContain("Command distill-no-such-command is no script, unit or installed command.");
        problems.ShouldContain("Flag -NoSuchFlag is not in deploy/deploy.ps1.");
        problems.ShouldContain("Flag --no-such-flag is not in deploy/distill-reset-owner.");
        problems.ShouldContain("distill-instance has no subcommand no-such-subcommand.");
        problems.ShouldContain("A call of deploy.ps1 lacks -HideSetupLink.");
        problems.Count.ShouldBe(PlantedMistakes);
    }

    [Test]
    public void The_checker_accepts_real_references_and_leaves_external_tools_alone()
    {
        const string guide = """
            `journalctl -u distill-api --since today --no-pager | tail -n 50`, `distill-install-release --rollback`,
            `systemctl list-timers distill-backup.timer`, `distill-update <version>`, `distill-instance setup-link anna`,
            `pwsh -File scripts/start-distill.ps1`, `--speech-models yes|no`, `-RunnerHost`, [deployment](docs/deployment.md),
            a bare mention of `deploy/deploy.ps1`.
            """;

        InstallGuideReferenceChecker.Check(guide, Exists, Read).Problems.ShouldBeEmpty();
    }

    [Test]
    public void Agents_file_and_readme_point_to_the_guide()
    {
        Read("AGENTS.md")!.ShouldContain($"]({GuideFile})");
        Read("README.md")!.ShouldContain($"]({GuideFile})");
    }

    [Test]
    public void The_release_archive_carries_the_guide()
    {
        var script = Read("deploy/build-release.sh")!;
        var copy = script.IndexOf($"install -m 0644 \"$src/{GuideFile}\" \"$stage/{GuideFile}\"", StringComparison.Ordinal);
        var pack = script.IndexOf("tar -C \"$out\" -czf", StringComparison.Ordinal);

        copy.ShouldBeGreaterThan(0);
        pack.ShouldBeGreaterThan(copy);
    }
}
