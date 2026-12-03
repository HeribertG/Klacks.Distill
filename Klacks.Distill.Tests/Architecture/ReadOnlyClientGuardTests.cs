// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;
using static Klacks.Distill.Tests.Architecture.ReadOnlyClientGuardRules;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The guards every read-only web-source client shares, run once per provider description in <see cref="Cases"/>: only GET, exactly
/// one request message (in the client), no URL from an answer, an address built only in <c>BuildUri</c>, only allowed log
/// placeholders, the named HTTP client named only by the client, its constants, the setup and <c>Program.cs</c>, and every path
/// literal of the provider's code on its allow-list. Each check has a "detects" case with a deliberately bad sample. The
/// provider-specific checks stay in the provider's own guard (<see cref="MastodonReadOnlyGuardTests"/>).
/// </summary>
[TestFixture]
public class ReadOnlyClientGuardTests
{
    private const string ExpectedUserAgent = "Klacks.Distill";
    private const string SampleHttpClientName = "MastodonApiConstants.HttpClientName";
    private const int MinimumProviderFiles = 2;

    private static readonly string[] SampleTemplates =
        ["api/v1/apps/verify_credentials", "api/v1/accounts/verify_credentials", "api/v1/notifications", "api/v1/notifications/{id}"];

    private static readonly string[] SetupTokens =
        ["ReadOnlyRequestGuardHandler", "PrivateNetworkBlockingConnectCallback", "AllowAutoRedirect = false", "UseCookies = false", "UseProxy = false", "RemoveAllLoggers()"];

    private static IEnumerable<TestCaseData> Cases() => ReadOnlyClientGuardCases.All.Select(Case);

    [TestCaseSource(nameof(Cases))]
    public void The_guard_sees_the_client_and_the_constants(ReadOnlyClientGuardCase guardCase)
    {
        var names = FilesOf(guardCase).Select(path => Path.GetFileName(path)).ToList();

        names.Count.ShouldBeGreaterThan(MinimumProviderFiles);
        names.ShouldContain(guardCase.ClientFile);
        names.ShouldContain(guardCase.ConstantsFile);
    }

    [Test]
    public void The_method_policing_files_exist_and_build_no_request()
    {
        var policing = RepositoryPaths.ApiSourceFiles().Where(IsMethodPolicingFile).ToList();

        policing.Count.ShouldBe(MethodPolicingFiles.Length);
        policing.ShouldAllBe(path => CountRequestMessages(File.ReadAllText(path)) == 0);
    }

    [TestCaseSource(nameof(Cases))]
    public void The_client_uses_no_http_method_but_those_of_its_case_and_builds_exactly_one_request(ReadOnlyClientGuardCase guardCase)
    {
        var offenders = FilesOf(guardCase)
            .Where(path => IsInfrastructureFile(guardCase, path) && !IsMethodPolicingFile(path)
                && MethodsOutside(File.ReadAllText(path), guardCase.Methods).Count > 0)
            .Select(RepositoryPaths.Relative)
            .ToList();
        var requestCounts = FilesOf(guardCase)
            .Where(path => IsInfrastructureFile(guardCase, path))
            .ToDictionary(path => Path.GetFileName(path), path => CountRequestMessages(File.ReadAllText(path)));

        offenders.ShouldBeEmpty();
        requestCounts[guardCase.ClientFile].ShouldBe(1);
        requestCounts.Where(entry => entry.Key != guardCase.ClientFile).ShouldAllBe(entry => entry.Value == 0);
    }

    [TestCase("var r = new HttpRequestMessage(HttpMethod.Post, uri);")]
    [TestCase("var r = new HttpRequestMessage(HttpMethod.Delete, uri);")]
    [TestCase("var r = new HttpRequestMessage(new HttpMethod(\"PUT\"), uri);")]
    [TestCase("await client.PostAsJsonAsync(uri, body);")]
    [TestCase("await client.DeleteAsync(uri);")]
    [TestCase("await client.PostAsync(uri, content);")]
    public void The_guard_detects_a_method_other_than_get(string source)
    {
        UsesNonGetMethod(source).ShouldBeTrue();
    }

    [TestCase("var r = new HttpRequestMessage(HttpMethod.Get, uri);", "GET")]
    [TestCase("var r = new HttpRequestMessage(HttpMethod.Put, uri);", "PUT")]
    [TestCase("var r = new HttpRequestMessage(HttpMethod.Delete, uri);", "DELETE")]
    [TestCase("var r = new HttpRequestMessage(new HttpMethod(\"PATCH\"), uri);", "CUSTOM")]
    [TestCase("await client.GetStringAsync(uri);", "GET")]
    [TestCase("await client.PutAsJsonAsync(uri, body);", "PUT")]
    [TestCase("await client.DeleteAsync(uri);", "DELETE")]
    public void The_guard_detects_a_method_outside_a_post_only_case(string source, string expected)
    {
        MethodsOutside(source, ["POST"]).ShouldBe([expected]);
    }

    [TestCase("var r = new HttpRequestMessage(HttpMethod.Post, uri);")]
    [TestCase("await client.PostAsync(uri, content);")]
    [TestCase("await client.PostAsJsonAsync(uri, body);")]
    [TestCase("/// <see cref=\"HttpMethod.Get\"/>\n// HttpMethod.Delete")]
    public void The_guard_accepts_the_post_of_a_post_only_case_and_ignores_comments(string source)
    {
        MethodsOutside(source, ["POST"]).ShouldBeEmpty();
    }

    [Test]
    public void A_get_only_case_still_detects_a_post()
    {
        MethodsOutside("var r = new HttpRequestMessage(HttpMethod.Post, uri);", ReadOnlyClientGuardCases.Mastodon.Methods).ShouldBe(["POST"]);
        MethodsOutside("var r = new HttpRequestMessage(HttpMethod.Get, uri);", ReadOnlyClientGuardCases.Mastodon.Methods).ShouldBeEmpty();
        ReadOnlyClientGuardCases.Misskey.Methods.ShouldBe(["POST"]);
    }

    [Test]
    public void The_guard_counts_the_request_messages()
    {
        CountRequestMessages("a = new HttpRequestMessage(HttpMethod.Get, u); b = new HttpRequestMessage(HttpMethod.Get, v);").ShouldBe(2);
    }

    [TestCaseSource(nameof(Cases))]
    public void Only_the_client_the_constants_and_the_setup_name_the_http_client(ReadOnlyClientGuardCase guardCase)
    {
        var allowed = new[] { guardCase.ClientFile, guardCase.ConstantsFile, SetupFile, ProgramFile };
        var offenders = RepositoryPaths.ApiSourceFiles()
            .Where(path => !allowed.Contains(Path.GetFileName(path))
                && UsesNamedHttpClient(File.ReadAllText(path), guardCase.HttpClientNameConstant))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("using var client = factory.CreateClient(MastodonApiConstants.HttpClientName);")]
    [TestCase("services.AddHttpClient(MastodonApiConstants . HttpClientName);")]
    [TestCase("using static Klacks.Distill.Api.Infrastructure.Mastodon.MastodonApiConstants;")]
    public void The_guard_detects_a_use_of_the_named_http_client(string source)
    {
        UsesNamedHttpClient(source, SampleHttpClientName).ShouldBeTrue();
    }

    [TestCaseSource(nameof(Cases))]
    public void Every_path_literal_in_the_provider_code_is_an_allowed_path(ReadOnlyClientGuardCase guardCase)
    {
        var offenders = FilesOf(guardCase)
            .SelectMany(path => LiteralsOutsideAllowList(File.ReadAllText(path), guardCase.Templates, IsInfrastructureFile(guardCase, path))
                .Select(literal => $"{RepositoryPaths.Relative(path)}: {literal}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("const string Path = \"api/v1/statuses\";", "api/v1/statuses")]
    [TestCase("Send(\"api/v1/notifications/clear\");", "api/v1/notifications/clear")]
    [TestCase("Send(\"api/v1/apps\");", "api/v1/apps")]
    [TestCase("Send(\"oauth/token\");", "oauth/token")]
    [TestCase("Send(\"/api/v1/notifications\");", "/api/v1/notifications")]
    [TestCase("Send($\"api/v2/notifications/{id}\");", "api/v2/notifications/{id}")]
    [TestCase("Send(\"v0/topstories.json\");", "v0/topstories.json")]
    [TestCase("const string Path = \"api/i/read-all\";", "api/i/read-all")]
    [TestCase("const string Path = \"api/notifications/mark-all-as-read\";", "api/notifications/mark-all-as-read")]
    [TestCase("Send(\"/api/chat/messages/user-timeline\");", "/api/chat/messages/user-timeline")]
    public void The_guard_detects_a_literal_outside_the_allow_list(string source, string expected)
    {
        LiteralsOutsideAllowList(source, SampleTemplates).ShouldBe([expected]);
    }

    [Test]
    public void The_api_path_marker_applies_to_infrastructure_files_only_not_to_the_apps_own_routes()
    {
        const string route = "[Route(\"api/misskey-accounts\")]";

        LiteralsOutsideAllowList(route, SampleTemplates, inInfrastructure: true).ShouldBe(["api/misskey-accounts"]);
        LiteralsOutsideAllowList(route, SampleTemplates, inInfrastructure: false).ShouldBeEmpty();
    }

    [Test]
    public void The_guard_accepts_the_listed_paths_and_ignores_comments()
    {
        LiteralsOutsideAllowList(
                "const string A = \"api/v1/notifications\";\nconst string B = \"api/v1/notifications/{id}\";\n/// the \"api/v1/statuses\" path\n// \"oauth/token\"",
                SampleTemplates)
            .ShouldBeEmpty();
    }

    [TestCaseSource(nameof(Cases))]
    public void The_client_never_follows_a_url_from_an_answer(ReadOnlyClientGuardCase guardCase)
    {
        var offenders = FilesOf(guardCase)
            .Where(path => IsInfrastructureFile(guardCase, path) && UsesUrlFromAnswer(StripComments(File.ReadAllText(path))))
            .Select(RepositoryPaths.Relative)
            .ToList();
        var uriOffenders = FilesOf(guardCase)
            .SelectMany(path => UriConstructionOutside(File.ReadAllText(path), BuildUriMethod)
                .Select(line => $"{RepositoryPaths.Relative(path)}: {line}"))
            .ToList();

        offenders.ShouldBeEmpty();
        uriOffenders.ShouldBeEmpty();
        File.ReadAllText(PathOf(guardCase, SetupFile)).ShouldContain("AllowAutoRedirect = false");
    }

    [TestCase("var next = response.Headers.Location;")]
    [TestCase("var link = response.Headers.GetValues(\"Link\");")]
    [TestCase("var next = parsed.Link;")]
    [TestCase("request.RequestUri = next;")]
    public void The_guard_detects_the_use_of_a_url_from_an_answer(string source)
    {
        UsesUrlFromAnswer(source).ShouldBeTrue();
    }

    [Test]
    public void The_guard_detects_a_uri_built_outside_the_one_method()
    {
        UriConstructionOutside("    private static Uri Other(string a) =>\n        new Uri(a);\n", BuildUriMethod).Count.ShouldBe(1);
        UriConstructionOutside("    private static Uri BuildUri(string a) =>\n        new UriBuilder(a).Uri;\n", BuildUriMethod).ShouldBeEmpty();
    }

    [TestCaseSource(nameof(Cases))]
    public void The_setup_uses_the_private_address_callback_and_the_client_a_generic_user_agent(ReadOnlyClientGuardCase guardCase)
    {
        var setup = File.ReadAllText(PathOf(guardCase, SetupFile));

        SetupTokens.Where(token => !setup.Contains(token, StringComparison.Ordinal)).ShouldBeEmpty();
        guardCase.UserAgent.ShouldBe(ExpectedUserAgent);
        guardCase.UserAgent.ShouldNotMatch(@"\d");
    }

    [TestCaseSource(nameof(Cases))]
    public void No_log_call_in_the_provider_files_formats_a_host_url_id_text_or_exception_message(ReadOnlyClientGuardCase guardCase)
    {
        var offenders = FilesOf(guardCase)
            .SelectMany(path => LogViolations(File.ReadAllText(path), guardCase.ExtraLogPlaceholders)
                .Select(violation => $"{RepositoryPaths.Relative(path)}: {violation}"))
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

    [Test]
    public void An_extra_log_placeholder_is_allowed_only_where_the_provider_lists_it()
    {
        const string source = "logger.LogInformation(\"ended {State}\", state);";

        LogViolations(source).ShouldBe(["{State}"]);
        LogViolations(source, ["State"]).ShouldBeEmpty();
        LogViolations("logger.LogInformation(\"ended {Host}\", host);", ["State"]).ShouldBe(["{Host}"]);
    }

    private static TestCaseData Case(ReadOnlyClientGuardCase guardCase) =>
        new TestCaseData(guardCase).SetArgDisplayNames(guardCase.Name);
}
