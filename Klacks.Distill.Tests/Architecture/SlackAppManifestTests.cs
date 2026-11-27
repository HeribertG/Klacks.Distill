// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Infrastructure.Slack;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The manifest a user pastes into Slack asks for user scopes only, exactly the ones the client needs, no write scope, no bot, no
/// Socket Mode and no token rotation (design section 5). Read line by line; the file is small and fixed.
/// </summary>
[TestFixture]
public partial class SlackAppManifestTests
{
    private const int MaxNameLength = 35;
    private const int MaxDescriptionLength = 140;
    private const string WriteScopeMarker = ":write";

    private string _manifest = null!;

    [SetUp]
    public void SetUp() => _manifest = new EmbeddedSlackAppManifestSource().Read();

    [Test]
    public void The_manifest_asks_for_exactly_the_user_scopes_the_client_needs()
    {
        var expected = SlackApiMethods.ScopesByMethod.Values.SelectMany(scopes => scopes).Distinct().ToList();

        UserScopes(_manifest).ShouldBe(expected, ignoreOrder: true);
    }

    [Test]
    public void The_manifest_has_no_write_scope_no_bot_no_socket_mode_no_rotation_and_no_redirect()
    {
        _manifest.ShouldNotContain(WriteScopeMarker);
        _manifest.ShouldNotContain("bot_user");
        _manifest.ShouldNotContain("redirect_urls");
        _manifest.ShouldNotContain("pkce_enabled");
        BotScopesLine().IsMatch(_manifest).ShouldBeFalse();
        _manifest.ShouldContain("socket_mode_enabled: false");
        _manifest.ShouldContain("token_rotation_enabled: false");
        _manifest.ShouldContain("org_deploy_enabled: false");
    }

    [Test]
    public void The_name_and_the_description_fit_slacks_limits()
    {
        var name = NameLine().Match(_manifest).Groups["value"].Value;
        var description = DescriptionLine().Match(_manifest).Groups["value"].Value;

        name.ShouldBe("Distill (nur lesen)");
        name.Length.ShouldBeLessThanOrEqualTo(MaxNameLength);
        description.ShouldNotBeEmpty();
        description.Length.ShouldBeLessThanOrEqualTo(MaxDescriptionLength);
    }

    internal static IReadOnlyList<string> UserScopes(string manifest)
    {
        var lines = manifest.ReplaceLineEndings("\n").Split('\n');
        var start = Array.FindIndex(lines, line => UserScopesHeader().IsMatch(line));
        start.ShouldBeGreaterThanOrEqualTo(0);
        return lines.Skip(start + 1)
            .TakeWhile(line => ScopeItem().IsMatch(line))
            .Select(line => ScopeItem().Match(line).Groups["scope"].Value)
            .ToList();
    }

    [GeneratedRegex(@"^\s{4}user:\s*$")]
    private static partial Regex UserScopesHeader();

    [GeneratedRegex(@"^\s{6}- (?<scope>[a-z:.]+)\s*$")]
    private static partial Regex ScopeItem();

    [GeneratedRegex(@"^\s+bot:", RegexOptions.Multiline)]
    private static partial Regex BotScopesLine();

    [GeneratedRegex(@"^\s{2}name: (?<value>.+?)\s*$", RegexOptions.Multiline)]
    private static partial Regex NameLine();

    [GeneratedRegex(@"^\s{2}description: (?<value>.+?)\s*$", RegexOptions.Multiline)]
    private static partial Regex DescriptionLine();
}
