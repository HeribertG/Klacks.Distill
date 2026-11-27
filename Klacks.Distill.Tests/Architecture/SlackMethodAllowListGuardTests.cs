// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Infrastructure.Slack;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The Slack client may call exactly six read methods, on one fixed host that only the constants file names, and none of its scopes
/// writes. The manifest part follows in Task 4.
/// </summary>
[TestFixture]
public partial class SlackMethodAllowListGuardTests
{
    private const string ConstantsFile = "SlackApiConstants.cs";
    private const string WriteScopeMarker = ":write";

    private static readonly string[] ExpectedMethods =
        ["auth.test", "users.conversations", "conversations.history", "conversations.replies", "search.messages", "users.info"];

    [Test]
    public void The_client_may_call_exactly_the_six_read_methods_and_each_has_its_scopes()
    {
        SlackApiMethods.ReadMethods.ShouldBe(ExpectedMethods, ignoreOrder: true);
        SlackApiMethods.ScopesByMethod.Keys.ShouldBe(ExpectedMethods, ignoreOrder: true);
    }

    [Test]
    public void No_scope_of_the_client_writes()
    {
        SlackApiMethods.ScopesByMethod.Values.SelectMany(scopes => scopes)
            .ShouldAllBe(scope => !scope.Contains(WriteScopeMarker, StringComparison.Ordinal));
    }

    [Test]
    public void The_base_address_is_https_on_the_fixed_api_host()
    {
        SlackApiConstants.BaseAddress.ShouldBe("https://slack.com/api/");
    }

    [Test]
    public void Only_the_constants_file_names_the_slack_host_in_a_string()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .Where(path => Path.GetFileName(path) != ConstantsFile && SlackHostLiteral().IsMatch(File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void Every_scope_a_client_method_needs_is_in_the_manifest()
    {
        var manifestScopes = SlackAppManifestTests.UserScopes(new EmbeddedSlackAppManifestSource().Read());

        SlackApiMethods.ScopesByMethod.Values.SelectMany(scopes => scopes).ShouldAllBe(scope => manifestScopes.Contains(scope));
    }

    [GeneratedRegex("\"[^\"\\r\\n]*slack\\.com[^\"\\r\\n]*\"", RegexOptions.IgnoreCase)]
    private static partial Regex SlackHostLiteral();
}
