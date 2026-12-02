// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The Mastodon client may call exactly four paths, all with GET, on the host of the stored account, and never a URL it read from an
/// answer. The Mastodon files are every API file in <c>Infrastructure/Mastodon</c> and <c>Infrastructure/Network</c> and every API
/// file whose name holds <c>Mastodon</c>. Every guard that reads source text works on a function that takes the text, so each has a
/// "detects" case with a deliberately bad sample. The write endpoints of Mastodon's documentation are kept out of the whole API source
/// by <see cref="NoSendCodeGuardTests"/>; the code shape of these files is checked by <see cref="NetworkSourceCodeShapeGuardTests"/>.
/// </summary>
[TestFixture]
public partial class MastodonReadOnlyGuardTests
{
    private const string ClientFile = "MastodonApiClient.cs";
    private const string ConstantsFile = "MastodonApiConstants.cs";
    private const string SetupFile = "NetworkHttpClientSetup.cs";
    private const string ProgramFile = "Program.cs";
    private const string MastodonFolder = "Infrastructure/Mastodon/";
    private const string NetworkFolder = "Infrastructure/Network/";
    private const string MastodonMarker = "Mastodon";
    private const string SampleNotificationId = "77";
    private const string BuildUriMethod = "BuildUri";
    private const string SendMethod = "SendAsync";
    private const string GetMethod = "GetAsync";
    private const string ExpectedUserAgent = "Klacks.Distill";
    private const int MinimumMastodonFiles = 10;

    private static readonly string[] ExpectedPaths =
        ["api/v1/apps/verify_credentials", "api/v1/accounts/verify_credentials", "api/v1/notifications", "api/v1/notifications/{id}"];

    private static readonly string[] AllowedLogPlaceholders = ["AccountId", "Route", "Kind", "ExceptionType", "Result", "Count"];

    private static readonly string[] WritableScopesOfTheDocumentation =
    [
        "write", "write:accounts", "write:blocks", "write:bookmarks", "write:conversations", "write:favourites", "write:filters",
        "write:follows", "write:lists", "write:media", "write:mutes", "write:notifications", "write:reports", "write:statuses",
        "follow", "push", "admin:read", "admin:read:accounts", "admin:write", "admin:write:accounts", "admin:write:reports",
    ];

    private static readonly string[] SetupTokens =
        ["ReadOnlyRequestGuardHandler", "PrivateNetworkBlockingConnectCallback", "AllowAutoRedirect = false", "UseCookies = false", "UseProxy = false", "RemoveAllLoggers()"];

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
            var source = StripComments(File.ReadAllText(PathOf(name)));

            OtherUrlSource().IsMatch(source).ShouldBeFalse(name);
            AnswerUrlUse().IsMatch(source).ShouldBeFalse(name);
            NonGetMember().IsMatch(source).ShouldBeFalse(name);
            CountRequestMessages(source).ShouldBe(0, name);
            MastodonHttpClientUse().IsMatch(source).ShouldBeFalse(name);
        }
    }

    [Test]
    public void Only_the_client_and_the_setup_name_the_mastodon_http_client()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .Where(path => !HttpClientFiles.Contains(Path.GetFileName(path)) && UsesMastodonHttpClient(File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("using var client = factory.CreateClient(MastodonApiConstants.HttpClientName);")]
    [TestCase("services.AddHttpClient(MastodonApiConstants . HttpClientName);")]
    [TestCase("using static Klacks.Distill.Api.Infrastructure.Mastodon.MastodonApiConstants;")]
    public void The_guard_detects_a_use_of_the_mastodon_http_client(string source)
    {
        UsesMastodonHttpClient(source).ShouldBeTrue();
    }

    [Test]
    public void Every_api_v1_literal_in_the_mastodon_code_is_an_allowed_path()
    {
        var offenders = MastodonFiles()
            .SelectMany(path => LiteralsOutsideAllowList(File.ReadAllText(path)).Select(literal => $"{RepositoryPaths.Relative(path)}: {literal}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("const string Path = \"api/v1/statuses\";", "api/v1/statuses")]
    [TestCase("Send(\"api/v1/notifications/clear\");", "api/v1/notifications/clear")]
    [TestCase("Send(\"api/v1/apps\");", "api/v1/apps")]
    [TestCase("Send(\"oauth/token\");", "oauth/token")]
    [TestCase("Send(\"/api/v1/notifications\");", "/api/v1/notifications")]
    [TestCase("Send($\"api/v2/notifications/{id}\");", "api/v2/notifications/{id}")]
    public void The_guard_detects_a_literal_outside_the_allow_list(string source, string expected)
    {
        LiteralsOutsideAllowList(source).ShouldBe([expected]);
    }

    [Test]
    public void The_guard_accepts_the_four_paths_and_ignores_comments()
    {
        LiteralsOutsideAllowList(
                "const string A = \"api/v1/notifications\";\nconst string B = \"api/v1/notifications/{id}\";\n/// the \"api/v1/statuses\" path\n// \"oauth/token\"")
            .ShouldBeEmpty();
    }

    [Test]
    public void The_client_uses_no_http_method_but_get_and_builds_exactly_one_request()
    {
        var offenders = MastodonFiles()
            .Where(path => IsInfrastructureFile(path) && NonGetMember().IsMatch(File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();
        var requestCounts = MastodonFiles()
            .Where(IsInfrastructureFile)
            .ToDictionary(path => Path.GetFileName(path), path => CountRequestMessages(File.ReadAllText(path)));

        offenders.ShouldBeEmpty();
        requestCounts[ClientFile].ShouldBe(1);
        requestCounts.Where(entry => entry.Key != ClientFile).ShouldAllBe(entry => entry.Value == 0);
    }

    [TestCase("var r = new HttpRequestMessage(HttpMethod.Post, uri);")]
    [TestCase("var r = new HttpRequestMessage(HttpMethod.Delete, uri);")]
    [TestCase("var r = new HttpRequestMessage(new HttpMethod(\"PUT\"), uri);")]
    [TestCase("await client.PostAsJsonAsync(uri, body);")]
    [TestCase("await client.DeleteAsync(uri);")]
    [TestCase("await client.PostAsync(uri, content);")]
    public void The_guard_detects_a_method_other_than_get(string source)
    {
        NonGetMember().IsMatch(source).ShouldBeTrue();
    }

    [Test]
    public void The_guard_counts_the_request_messages()
    {
        CountRequestMessages("a = new HttpRequestMessage(HttpMethod.Get, u); b = new HttpRequestMessage(HttpMethod.Get, v);").ShouldBe(2);
    }

    [Test]
    public void The_client_never_follows_a_url_from_an_answer()
    {
        var offenders = MastodonFiles()
            .Where(path => IsInfrastructureFile(path) && AnswerUrlUse().IsMatch(StripComments(File.ReadAllText(path))))
            .Select(RepositoryPaths.Relative)
            .ToList();

        var uriOffenders = MastodonFiles()
            .SelectMany(path => UriConstructionOutside(File.ReadAllText(path), BuildUriMethod).Select(line => $"{RepositoryPaths.Relative(path)}: {line}"))
            .ToList();

        offenders.ShouldBeEmpty();
        uriOffenders.ShouldBeEmpty();
        File.ReadAllText(PathOf(SetupFile)).ShouldContain("AllowAutoRedirect = false");
    }

    [TestCase("var next = response.Headers.Location;")]
    [TestCase("var link = response.Headers.GetValues(\"Link\");")]
    [TestCase("var next = parsed.Link;")]
    [TestCase("request.RequestUri = next;")]
    public void The_guard_detects_the_use_of_a_url_from_an_answer(string source)
    {
        AnswerUrlUse().IsMatch(source).ShouldBeTrue();
    }

    [Test]
    public void The_guard_detects_a_uri_built_outside_the_one_method()
    {
        UriConstructionOutside("    private static Uri Other(string a) =>\n        new Uri(a);\n", BuildUriMethod).Count.ShouldBe(1);
        UriConstructionOutside("    private static Uri BuildUri(string a) =>\n        new UriBuilder(a).Uri;\n", BuildUriMethod).ShouldBeEmpty();
    }

    [Test]
    public void The_setup_uses_the_private_address_callback_and_removes_the_loggers()
    {
        var setup = File.ReadAllText(PathOf(SetupFile));

        SetupTokens.Where(token => !setup.Contains(token, StringComparison.Ordinal)).ShouldBeEmpty();
        MastodonApiConstants.UserAgent.ShouldBe(ExpectedUserAgent);
        MastodonApiConstants.UserAgent.ShouldNotMatch(@"\d");
    }

    [Test]
    public void The_client_checks_the_host_and_the_allow_list_before_every_send()
    {
        var client = File.ReadAllText(PathOf(ClientFile));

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

    [Test]
    public void No_log_call_in_the_mastodon_files_formats_a_host_url_id_text_or_exception_message()
    {
        var offenders = MastodonFiles()
            .SelectMany(path => LogViolations(File.ReadAllText(path)).Select(violation => $"{RepositoryPaths.Relative(path)}: {violation}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("logger.LogWarning(\"call for {Host} failed\", host);", "{Host}")]
    [TestCase("logger.LogWarning(\"call {Uri} failed\", uri);", "{Uri}")]
    [TestCase("logger.LogInformation(\"account {Id} read\", id);", "{Id}")]
    [TestCase("logger.LogWarning(\"read {Text}\", text);", "{Text}")]
    [TestCase("logger.LogWarning(\"read {Name}\", name);", "{Name}")]
    [TestCase("logger.LogWarning(exception, \"call failed\");", "non-literal template")]
    [TestCase("logger.LogError(\"call failed {ExceptionType}\", exception.Message);", ".Message")]
    public void The_guard_detects_a_log_call_that_formats_a_forbidden_value(string source, string expected)
    {
        LogViolations(source).ShouldContain(violation => violation.Contains(expected, StringComparison.Ordinal));
    }

    [Test]
    public void The_guard_accepts_the_allowed_log_placeholders()
    {
        LogViolations("logger.LogWarning(\"call {Route} for {AccountId} ended: {Kind} ({ExceptionType}) {Result}\", a, b, c, d, e);")
            .ShouldBeEmpty();
    }

    private static readonly string[] HttpClientFiles = [ClientFile, ConstantsFile, SetupFile, ProgramFile];

    private static readonly string[] HostBuildingFiles = [ClientFile, SetupFile];

    private static IEnumerable<string> MastodonFiles() =>
        RepositoryPaths.ApiSourceFiles().Where(path =>
        {
            var relative = RepositoryPaths.Relative(path).Replace('\\', '/');
            return relative.StartsWith(MastodonFolder, StringComparison.Ordinal)
                || relative.StartsWith(NetworkFolder, StringComparison.Ordinal)
                || Path.GetFileName(path).Contains(MastodonMarker, StringComparison.Ordinal);
        });

    private static bool IsInfrastructureFile(string path)
    {
        var relative = RepositoryPaths.Relative(path).Replace('\\', '/');
        return relative.StartsWith(MastodonFolder, StringComparison.Ordinal) || relative.StartsWith(NetworkFolder, StringComparison.Ordinal);
    }

    private static string PathOf(string fileName) =>
        MastodonFiles().Single(path => string.Equals(Path.GetFileName(path), fileName, StringComparison.Ordinal));

    private static string StripComments(string source) =>
        string.Join('\n', source.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));

    private static bool UsesMastodonHttpClient(string source) => MastodonHttpClientUse().IsMatch(source);

    private static int CountRequestMessages(string source) => RequestMessage().Matches(StripComments(source)).Count;

    private static IReadOnlyList<string> LiteralsOutsideAllowList(string source) =>
        StripComments(source).Split('\n')
            .SelectMany(line => StringLiteral().Matches(line).Select(match => match.Groups["text"].Value))
            .Where(text => ApiMarker().IsMatch(text) && !MastodonApiPaths.Templates.Contains(text, StringComparer.Ordinal))
            .ToList();

    private static IReadOnlyList<string> UriConstructionOutside(string source, string allowedMethod) =>
        LinesWithMethod(source)
            .Where(entry => entry.Method != allowedMethod && UriConstruction().IsMatch(entry.Line))
            .Select(entry => entry.Line.Trim())
            .ToList();

    private static bool SendStartsWithTheAllowList(string source) => SendStart().IsMatch(source);

    private static IReadOnlyList<string> CallersOf(string source, string method) =>
        LinesWithMethod(StripComments(source))
            .Where(entry => entry.Method != method && Regex.IsMatch(entry.Line, @"(?<![.\w])" + method + @"\("))
            .Select(entry => entry.Method)
            .Distinct()
            .ToList();

    private static IEnumerable<(string Method, string Line)> LinesWithMethod(string source)
    {
        var method = string.Empty;
        foreach (var line in source.Split('\n'))
        {
            var declaration = MemberDeclaration().Match(line);
            if (declaration.Success)
            {
                method = declaration.Groups["name"].Value;
            }

            yield return (method, line);
        }
    }

    private static IReadOnlyList<string> LogViolations(string source)
    {
        var violations = new List<string>();
        foreach (Match call in LogCall().Matches(StripComments(source)))
        {
            var arguments = call.Groups["args"].Value.Trim();
            if (!arguments.StartsWith('"'))
            {
                violations.Add("non-literal template");
                continue;
            }

            violations.AddRange(Placeholder().Matches(arguments)
                .Select(match => match.Groups["name"].Value)
                .Where(name => !AllowedLogPlaceholders.Contains(name, StringComparer.Ordinal))
                .Select(name => $"{{{name}}}"));
            if (ForbiddenLogArgument().IsMatch(arguments))
            {
                violations.Add(".Message or ToString in a log argument");
            }
        }

        return violations;
    }

    [GeneratedRegex(@"\bMastodonApiConstants\s*\.\s*HttpClientName\b|\busing\s+static\s+[\w.]*\bMastodonApiConstants\s*;")]
    private static partial Regex MastodonHttpClientUse();

    [GeneratedRegex("\"(?<text>(?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex StringLiteral();

    [GeneratedRegex(@"api/v\d+/|oauth/", RegexOptions.IgnoreCase)]
    private static partial Regex ApiMarker();

    [GeneratedRegex(@"HttpMethod\s*\.\s*(?:Post|Put|Delete|Patch|Head|Options|Trace|Connect)\b|new\s+HttpMethod\s*\(|\b(?:Post|Put|Patch|Delete)(?:AsJson)?Async\b")]
    private static partial Regex NonGetMember();

    [GeneratedRegex(@"new\s+HttpRequestMessage\s*\(")]
    private static partial Regex RequestMessage();

    [GeneratedRegex("\"Link\"|\\.Link\\b|Headers\\s*\\.\\s*Location\\b|\\bRequestUri\\s*=")]
    private static partial Regex AnswerUrlUse();

    [GeneratedRegex(@"\bnew\s+Uri\s*\(|\bUriBuilder\b")]
    private static partial Regex UriConstruction();

    [GeneratedRegex(@"\bSlackWorkspaceUrl\b|\bnew\s+Uri\s*\(|\bUriBuilder\b|\bUri\.TryCreate\b")]
    private static partial Regex OtherUrlSource();

    [GeneratedRegex(@"Task<NetworkReply>\s+SendAsync\([^)]*\)\s*\{\s*MastodonApiPaths\.AllowList\.EnsureAllowed\(HttpMethod\.Get,")]
    private static partial Regex SendStart();

    [GeneratedRegex("\"[^\"\\r\\n]*mastodon\\.[a-z]{2,}[^\"\\r\\n]*\"", RegexOptions.IgnoreCase)]
    private static partial Regex MastodonHostLiteral();

    [GeneratedRegex(@"^    (?:public|private|internal|protected)\s[^=;(]*?\b(?<name>\w+)\s*(?:<[^>]*>)?\(")]
    private static partial Regex MemberDeclaration();

    [GeneratedRegex(@"\b\w*[lL]ogger\s*\.\s*Log(?:Trace|Debug|Information|Warning|Error|Critical)\s*\((?<args>[^;]*?)\)\s*;", RegexOptions.Singleline)]
    private static partial Regex LogCall();

    [GeneratedRegex(@"\{(?<name>\w+)(?:[:,][^}]*)?\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\.Message\b|\.ToString\s*\(|\.StackTrace\b")]
    private static partial Regex ForbiddenLogArgument();
}
