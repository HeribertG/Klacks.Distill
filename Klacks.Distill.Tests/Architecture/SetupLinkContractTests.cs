// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The setup link is read in three places that cannot share code: the API makes the code (<see cref="SetupCodeRules"/>), the UI reads
/// it from the link (<c>setup-code.constants.ts</c>) and the server command <c>deploy/distill-setup-link</c> checks its shape and asks
/// the API whether the setup is open by looking for <see cref="SetupOpenMarker"/> in the answer of <c>GET api/session</c> (the API side
/// of that marker is pinned in <c>InternetModeApiTests</c>). The company-server tool <c>company-server/distill-instance</c> carries the same
/// two lines. These tests keep the copies equal to the API's rules.
/// </summary>
[TestFixture]
public class SetupLinkContractTests
{
    internal const string SetupOpenMarker = "\"state\":\"SetupRequired\"";

    private static string RepositoryRoot() => Path.GetDirectoryName(RepositoryPaths.ApiRoot())!;

    private static string ReadRepositoryFile(params string[] parts) => File.ReadAllText(Path.Combine([RepositoryRoot(), .. parts]));

    [Test]
    public void The_ui_knows_the_code_rules_of_the_api()
    {
        var constants = ReadRepositoryFile("Klacks.Distill.Ui", "src", "app", "domain", "constants", "setup-code.constants.ts");

        constants.ShouldContain($"SETUP_CODE_ALPHABET = '{SetupCodeRules.Alphabet}';");
        constants.ShouldContain($"SETUP_CODE_LENGTH = {SetupCodeRules.Length};");
        constants.ShouldContain($"SETUP_CODE_SEPARATOR = '{SetupCodeRules.GroupSeparator}';");
        constants.ShouldContain($"SETUP_CODE_MAX_LENGTH = {SetupCodeRules.MaxInputLength};");
    }

    [Test]
    public void The_server_command_checks_the_code_shape_of_the_api_and_looks_for_the_open_setup_marker()
    {
        var script = ReadRepositoryFile("deploy", SetupCodeRules.LinkCommand);
        var group = $"[{SetupCodeRules.Alphabet}]{{{SetupCodeRules.GroupLength}}}";
        var groups = SetupCodeRules.Length / SetupCodeRules.GroupLength;

        script.ShouldContain($"readonly code_shape='^{group}({SetupCodeRules.GroupSeparator}{group}){{{groups - 1}}}$'");
        script.ShouldContain($"readonly setup_open='{SetupOpenMarker}'");
    }

    [Test]
    public void The_company_server_tool_checks_the_same_code_shape_and_marker()
    {
        var script = ReadRepositoryFile("company-server", "distill-instance");
        var group = $"[{SetupCodeRules.Alphabet}]{{{SetupCodeRules.GroupLength}}}";
        var groups = SetupCodeRules.Length / SetupCodeRules.GroupLength;

        script.ShouldContain($"readonly code_shape='^{group}({SetupCodeRules.GroupSeparator}{group}){{{groups - 1}}}$'");
        script.ShouldContain($"readonly setup_open='{SetupOpenMarker}'");
    }
}
