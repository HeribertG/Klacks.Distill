// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Shouldly;
using static Klacks.Distill.Tests.Architecture.ReadOnlyClientGuardRules;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The Mastodon-specific read-only guards: the Mastodon client may call exactly four paths, all with GET, on the host of the stored
/// account (checked again before every send, together with the token), the reader, the pass and the link builder hold no request and
/// no address of their own, no Mastodon host is spelled anywhere, and the accepted token scopes are read-only. The Mastodon files are
/// every API file in <c>Infrastructure/Mastodon</c> and <c>Infrastructure/Network</c> and every API file whose name holds
/// <c>Mastodon</c>. The checks every read-only client shares (only GET, one request message, no URL from an answer, log placeholders,
/// the named client, path literals) run for Mastodon in <see cref="ReadOnlyClientGuardTests"/>. Every guard that reads source text
/// works on a function that takes the text, so each has a "detects" case with a deliberately bad sample. The write endpoints of
/// Mastodon's documentation are kept out of the whole API source by <see cref="NoSendCodeGuardTests"/>; the code shape of these files
/// is checked by <see cref="NetworkSourceCodeShapeGuardTests"/>.
/// </summary>
[TestFixture]
public partial class MastodonReadOnlyGuardTests
{
    private const string ClientFile = "MastodonApiClient.cs";
    private const string HttpClientNameConstant = "MastodonApiConstants.HttpClientName";
    private const string SampleNotificationId = "77";
    private const string SendMethod = "SendAsync";
    private const string GetMethod = "GetAsync";
    private const int MinimumMastodonFiles = 10;

    private static readonly ReadOnlyClientGuardCase Mastodon = new(
        "Mastodon", "Infrastructure/Mastodon/", "Mastodon", ClientFile, "MastodonApiConstants.cs", HttpClientNameConstant,
        MastodonApiPaths.Templates, MastodonApiConstants.UserAgent);

    private static readonly string[] ExpectedPaths =
        ["api/v1/apps/verify_credentials", "api/v1/accounts/verify_credentials", "api/v1/notifications", "api/v1/notifications/{id}"];

    private static readonly string[] WritableScopesOfTheDocumentation =
    [
        "write", "write:accounts", "write:blocks", "write:bookmarks", "write:conversations", "write:favourites", "write:filters",
        "write:follows", "write:lists", "write:media", "write:mutes", "write:notifications", "write:reports", "write:statuses",
        "follow", "push", "admin:read", "admin:read:accounts", "admin:write", "admin:write:accounts", "admin:write:reports",
    ];

    private static readonly string[] HostBuildingFiles = [ClientFile, SetupFile];

    [Test]
    public void The_client_may_call_exactly_four_paths_and_only_with_get()
    {
        MastodonApiPaths.Templates.ShouldBe(ExpectedPaths, ignoreOrder: true);
        foreach (var template in MastodonApiPaths.Templates)
        {
            var path = template.Replace("{id}", SampleNotificationId, StringComparison.Ordinal);
            MastodonApiPaths.AllowList.IsAllowed(HttpMethod.Get, path).ShouldBeTrue(path);
            MastodonApiPaths.AllowList.IsAllowed(HttpMethod.Post, path).ShouldBeFalse(path);
            MastodonApiPaths.AllowList.IsAllowed(HttpMethod.Delete, path).ShouldBeFalse(path);
        }
    }

    [Test]
    public void The_guard_sees_the_mastodon_files()
    {
        MastodonFiles().Count().ShouldBeGreaterThan(MinimumMastodonFiles);
        MastodonFiles().Select(path => Path.GetFileName(path)).ShouldContain(ClientFile);
    }

    [Test]
    public void The_guard_covers_the_reader_the_pass_and_the_link_builder()
    {
        var names = MastodonFiles().Select(path => Path.GetFileName(path)).ToList();

        names.ShouldContain("MastodonChatReader.cs");
        names.ShouldContain("MastodonPass.cs");
        names.ShouldContain("MastodonNoteLinkBuilder.cs");
    }

    [Test]
    public void The_reader_and_the_pass_hold_no_request_and_no_address_of_their_own()
    {
        foreach (var name in new[] { "MastodonChatReader.cs", "MastodonPass.cs", "MastodonNoteLinkBuilder.cs" })
        {
            var source = StripComments(File.ReadAllText(PathOf(Mastodon, name)));

            OtherUrlSource().IsMatch(source).ShouldBeFalse(name);
            UsesUrlFromAnswer(source).ShouldBeFalse(name);
            UsesNonGetMethod(source).ShouldBeFalse(name);
            CountRequestMessages(source).ShouldBe(0, name);
            UsesNamedHttpClient(source, HttpClientNameConstant).ShouldBeFalse(name);
        }
    }

    [Test]
    public void The_client_checks_the_host_and_the_allow_list_before_every_send()
    {
        var client = File.ReadAllText(PathOf(Mastodon, ClientFile));

        SendStartsWithTheAllowList(client).ShouldBeTrue();
        CallersOf(client, SendMethod).ShouldBe([GetMethod]);
        var getLines = string.Join('\n', LinesWithMethod(client).Where(entry => entry.Method == GetMethod).Select(entry => entry.Line));
        getLines.IndexOf("NetworkHostRule.Normalize(", StringComparison.Ordinal).ShouldBeGreaterThanOrEqualTo(0);
        getLines.IndexOf("NetworkHostRule.Normalize(", StringComparison.Ordinal)
            .ShouldBeLessThan(getLines.IndexOf("SendAsync(", StringComparison.Ordinal));
        getLines.IndexOf("MastodonTokenRules.IsToken(", StringComparison.Ordinal)
            .ShouldBeLessThan(getLines.IndexOf("SendAsync(", StringComparison.Ordinal));
    }

    [Test]
    public void The_guard_detects_a_send_that_does_not_start_with_the_allow_list()
    {
        SendStartsWithTheAllowList("private async Task<NetworkReply> SendAsync(string a)\n    {\n        var x = 1;\n        MastodonApiPaths.AllowList.EnsureAllowed(HttpMethod.Get, a);\n    }")
            .ShouldBeFalse();
        SendStartsWithTheAllowList("private async Task<NetworkReply> SendAsync(string a)\n    {\n        MastodonApiPaths.AllowList.EnsureAllowed(HttpMethod.Get, a);\n    }")
            .ShouldBeTrue();
    }

    [Test]
    public void The_guard_finds_a_second_caller_of_send()
    {
        CallersOf("    public async Task A()\n    {\n        await SendAsync(x);\n    }\n    private async Task B()\n    {\n        await SendAsync(y);\n    }\n", SendMethod)
            .ShouldBe(["A", "B"]);
    }

    [Test]
    public void No_mastodon_host_name_is_spelled_in_the_api_source()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .Where(path => MastodonHostLiteral().IsMatch(StripComments(File.ReadAllText(path))))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("var host = \"mastodon.social\";")]
    [TestCase("var host = \"https://Mastodon.Online/\";")]
    [TestCase("var host = \"x.mastodon.example\";")]
    public void The_guard_detects_a_spelled_mastodon_host(string source)
    {
        MastodonHostLiteral().IsMatch(source).ShouldBeTrue();
    }

    [Test]
    public void The_stored_host_is_the_only_source_of_the_request_host()
    {
        var offenders = MastodonFiles()
            .Where(path => !HostBuildingFiles.Contains(Path.GetFileName(path)) && OtherUrlSource().IsMatch(StripComments(File.ReadAllText(path))))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("var url = account.SlackWorkspaceUrl;")]
    [TestCase("var uri = new Uri(text);")]
    [TestCase("var builder = new UriBuilder();")]
    [TestCase("if (Uri.TryCreate(text, UriKind.Absolute, out var uri)) { }")]
    public void The_guard_detects_another_source_of_a_url(string source)
    {
        OtherUrlSource().IsMatch(source).ShouldBeTrue();
    }

    [Test]
    public void The_accepted_token_scopes_are_read_only()
    {
        WritableScopesOfTheDocumentation.Where(MastodonScopeRule.IsReadOnly).ShouldBeEmpty();
        new[] { "read", "read:notifications", "read:accounts", "profile" }.ShouldAllBe(scope => MastodonScopeRule.IsReadOnly(scope));
    }

    private static IEnumerable<string> MastodonFiles() => FilesOf(Mastodon);

    private static bool SendStartsWithTheAllowList(string source) => SendStart().IsMatch(source);

    [GeneratedRegex(@"\bSlackWorkspaceUrl\b|\bnew\s+Uri\s*\(|\bUriBuilder\b|\bUri\.TryCreate\b")]
    private static partial Regex OtherUrlSource();

    [GeneratedRegex(@"Task<NetworkReply>\s+SendAsync\([^)]*\)\s*\{\s*MastodonApiPaths\.AllowList\.EnsureAllowed\(HttpMethod\.Get,")]
    private static partial Regex SendStart();

    [GeneratedRegex("\"[^\"\\r\\n]*mastodon\\.[a-z]{2,}[^\"\\r\\n]*\"", RegexOptions.IgnoreCase)]
    private static partial Regex MastodonHostLiteral();
}
