// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Infrastructure.Slack;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The Slack client may call exactly seven read methods (<c>conversations.info</c> since feature F37), on one fixed host that only the constants file names, and none of its scopes
/// writes. The manifest part follows in Task 4.
/// </summary>
[TestFixture]
public partial class SlackMethodAllowListGuardTests
{
    private const string ConstantsFile = "SlackApiConstants.cs";
    private const string WriteScopeMarker = ":write";

    private static readonly string[] ExpectedMethods =
        [
            "auth.test", "users.conversations", "conversations.history", "conversations.replies", "conversations.info", "search.messages",
            "users.info",
        ];

    [Test]
    public void The_client_may_call_exactly_the_seven_read_methods_and_each_has_its_scopes()
    {
        SlackApiMethods.ReadMethods.ShouldBe(ExpectedMethods, ignoreOrder: true);
        SlackApiMethods.ScopesByMethod.Keys.ShouldBe(ExpectedMethods, ignoreOrder: true);
    }

    [Test]
    public void Conversations_info_needs_only_the_scopes_of_the_direct_conversation_list_and_no_channel_scope()
    {
        SlackApiMethods.ScopesByMethod[SlackApiMethods.ConversationsInfo].ShouldBe(
            SlackApiMethods.ScopesByMethod[SlackApiMethods.UsersConversations], ignoreOrder: true);
        SlackApiMethods.ScopesByMethod.Values.SelectMany(scopes => scopes)
            .ShouldNotContain("channels:read");
        SlackApiMethods.ScopesByMethod.Values.SelectMany(scopes => scopes)
            .ShouldNotContain("groups:read");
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

    [Test]
    public void Only_the_slack_client_and_its_http_setup_use_the_slack_http_client_or_its_address()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .Where(path => !SlackHttpFiles.Contains(Path.GetFileName(path)) && UsesSlackHttpClient(File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty(
            "Only SlackApiClient (the read-only client) and SlackHttpClientSetup may name the Slack HTTP client or its base address; "
            + "go through SlackApiClient instead.");
    }

    [TestCase("using var client = factory.CreateClient(SlackApiConstants.HttpClientName);")]
    [TestCase("var uri = new Uri(SlackApiConstants . BaseAddress);")]
    [TestCase("using static Klacks.Distill.Api.Infrastructure.Slack.SlackApiConstants;")]
    public void The_guard_detects_a_use_of_the_slack_http_client_or_its_address(string source)
    {
        UsesSlackHttpClient(source).ShouldBeTrue();
    }

    [Test]
    public void The_guard_ignores_other_slack_constants()
    {
        UsesSlackHttpClient("var limit = SlackApiConstants.MaxResponseBytes; var name = MicrosoftIdentityConstants.HttpClientName;").ShouldBeFalse();
    }

    private static readonly string[] SlackHttpFiles = [ConstantsFile, "SlackApiClient.cs", "SlackHttpClientSetup.cs"];

    private static bool UsesSlackHttpClient(string source) => SlackHttpClientUse().IsMatch(source);

    [GeneratedRegex(@"\bSlackApiConstants\s*\.\s*(?:HttpClientName|BaseAddress)\b|\busing\s+static\s+[\w.]*\bSlackApiConstants\s*;")]
    private static partial Regex SlackHttpClientUse();

    [GeneratedRegex("\"[^\"\\r\\n]*slack\\.com[^\"\\r\\n]*\"", RegexOptions.IgnoreCase)]
    private static partial Regex SlackHostLiteral();
}
