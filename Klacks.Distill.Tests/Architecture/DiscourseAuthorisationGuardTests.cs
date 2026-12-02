// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;
using Shouldly;
using static Klacks.Distill.Tests.Architecture.ReadOnlyClientGuardRules;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The guards of the Discourse device authorisation (every API file in <c>Infrastructure/DiscourseAuthorisation</c>): the client may
/// send exactly four requests (the list is written out here, not read from the client's own list), no file there sets a header or
/// holds a key or client id header, the one request message of the folder is built in the client, the device request body has exactly
/// six fields and the poll body one, no address from an answer is ever requested (the one place that parses a link only compares it
/// with the stored host), and no log call formats content. Every guard that reads source text works on a function that takes the
/// text, so each has a "detects" case with a deliberately bad sample.
/// </summary>
[TestFixture]
public partial class DiscourseAuthorisationGuardTests
{
    private const string Folder = "Infrastructure/DiscourseAuthorisation/";
    private const string ClientFile = "DiscourseAuthorisationClient.cs";
    private const string ConstantsFile = "DiscourseAuthorisationConstants.cs";
    private const string GuardHandlerFile = "DiscourseAuthorisationGuardHandler.cs";
    private const string LinkParsingMethod = "TryReadRequestToken";
    private const string ClientIdHeaderConstant = "ClientIdHeader";
    private const string ClientIdHeaderValue = "User-Api-Client-Id";
    private const string DeviceBodyName = "DeviceBody";
    private const string PollBodyName = "PollBody";
    private const int MinimumFiles = 8;

    private static readonly (HttpMethod Method, string Path)[] FourRoutes =
    [
        (HttpMethod.Head, "user-api-key/new"),
        (HttpMethod.Get, "site/basic-info.json"),
        (HttpMethod.Post, "user-api-key/device.json"),
        (HttpMethod.Post, "user-api-key/device/poll.json"),
    ];

    private static readonly string[] DeviceBodyProperties = ["ApplicationName", "ClientId", "Scopes", "PublicKey", "Nonce", "Padding"];

    private static readonly string[] PollBodyProperties = ["DeviceCode"];

    private static readonly string[] AuthorisationLogPlaceholders = ["AttemptId", "State"];

    [Test]
    public void The_guard_sees_the_authorisation_files()
    {
        Files().Count().ShouldBeGreaterThan(MinimumFiles);
        Files().Select(path => Path.GetFileName(path)).ShouldContain(ClientFile);
        Files().Select(path => Path.GetFileName(path)).ShouldContain(GuardHandlerFile);
    }

    [Test]
    public void The_authorisation_routes_are_exactly_the_four()
    {
        DiscourseAuthorisationRoutes.All.ShouldBe(FourRoutes, ignoreOrder: true);
    }

    [Test]
    public void The_authorisation_files_never_set_a_user_api_key_header()
    {
        var offenders = Files()
            .Where(path => SetsAHeader(File.ReadAllText(path)) || NamesAKeyOrClientIdHeader(Path.GetFileName(path), File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("request.Headers.Add(\"User-Api-Key\", key);")]
    [TestCase("request.Headers.TryAddWithoutValidation(\"X-Other\", value);")]
    [TestCase("client.DefaultRequestHeaders.Add(\"Accept\", value);")]
    [TestCase("request.Headers.Authorization = value;")]
    [TestCase("request.Headers.UserAgent.ParseAdd(agent);")]
    public void The_guard_detects_a_header_set_in_the_authorisation_code(string source)
    {
        SetsAHeader(source).ShouldBeTrue();
    }

    [TestCase("Client.cs", "request.Headers.Add(DiscourseApiConstants.KeyHeader, key);")]
    [TestCase("Client.cs", "var name = \"User-Api-Key\";")]
    [TestCase("Client.cs", "request.Headers.Contains(DiscourseAuthorisationConstants.ClientIdHeader)")]
    [TestCase("Client.cs", "var name = \"User-Api-Client-Id\";")]
    public void The_guard_detects_a_key_or_client_id_header_name_outside_the_constants_and_the_guard_handler(string file, string source)
    {
        NamesAKeyOrClientIdHeader(file, source).ShouldBeTrue();
    }

    [TestCase(GuardHandlerFile, "request.Headers.Contains(DiscourseApiConstants.KeyHeader)")]
    [TestCase(ConstantsFile, "internal const string ClientIdHeader = \"User-Api-Client-Id\";")]
    public void The_guard_accepts_the_refusal_of_those_headers_in_the_guard_handler_and_the_constants(string file, string source)
    {
        NamesAKeyOrClientIdHeader(file, source).ShouldBeFalse();
    }

    [Test]
    public void The_only_new_HttpRequestMessage_in_the_folder_is_in_the_client()
    {
        var counts = Files().ToDictionary(path => Path.GetFileName(path), path => RequestMessagesBuilt(File.ReadAllText(path)));

        counts[ClientFile].ShouldBe(1);
        counts.Where(entry => entry.Key != ClientFile).ShouldAllBe(entry => entry.Value == 0);
    }

    [TestCase("var r = new HttpRequestMessage(HttpMethod.Get, uri);", 1)]
    [TestCase("private static HttpRequestMessage Build(string a) =>\n        new(method, uri);", 1)]
    [TestCase("HttpRequestMessage r = new(HttpMethod.Get, uri);", 1)]
    [TestCase("protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)", 0)]
    [TestCase("a = new HttpRequestMessage(M, u); b = new HttpRequestMessage(M, v);", 2)]
    public void The_guard_counts_the_request_messages_a_file_builds(string source, int expected)
    {
        RequestMessagesBuilt(source).ShouldBe(expected);
    }

    [Test]
    public void The_device_request_body_type_has_exactly_six_properties_and_the_poll_body_one()
    {
        PropertyNamesOf(BodyType(DeviceBodyName)).ShouldBe(DeviceBodyProperties, ignoreOrder: true);
        PropertyNamesOf(BodyType(PollBodyName)).ShouldBe(PollBodyProperties, ignoreOrder: true);
    }

    [Test]
    public void The_guard_detects_an_extra_property_in_a_body_type()
    {
        PropertyNamesOf(typeof(DeviceBodyWithAnExtraField)).Except(DeviceBodyProperties).ShouldBe(["Cookie"]);
        PropertyNamesOf(typeof(PollBodyWithAnExtraField)).Except(PollBodyProperties).ShouldBe(["ClientId"]);
    }

    [Test]
    public void No_url_from_an_answer_is_requested()
    {
        var parsed = Files()
            .SelectMany(path => UrlParsedOutside(File.ReadAllText(path), LinkParsingMethod).Select(line => $"{RepositoryPaths.Relative(path)}: {line}"))
            .ToList();
        var followed = Files()
            .Where(path => UsesUrlFromAnswer(StripComments(File.ReadAllText(path))))
            .Select(RepositoryPaths.Relative)
            .ToList();
        var plainLink = Files().Where(path => ReadsThePlainVerificationLink(File.ReadAllText(path))).Select(RepositoryPaths.Relative).ToList();

        parsed.ShouldBeEmpty();
        followed.ShouldBeEmpty();
        plainLink.ShouldBeEmpty();
    }

    [Test]
    public void The_link_parser_only_compares_and_never_requests()
    {
        var client = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), Folder, ClientFile));
        var parser = string.Join('\n', LinesWithMethod(client).Where(entry => entry.Method == LinkParsingMethod).Select(entry => entry.Line));

        parser.ShouldContain("Uri.TryCreate(");
        parser.ShouldNotContain("SendAsync");
        parser.ShouldNotContain("GetAsync");
        parser.ShouldNotContain("BuildRequest");
    }

    [TestCase("var uri = new Uri(answer.VerificationUri);", 1)]
    [TestCase("if (Uri.TryCreate(link, UriKind.Absolute, out var uri)) { }", 1)]
    [TestCase("    private static bool Other(string a)\n    {\n        return Uri.TryCreate(a, UriKind.Absolute, out var uri);\n    }", 1)]
    [TestCase("    private static bool TryReadRequestToken(string a)\n    {\n        return Uri.TryCreate(a, UriKind.Absolute, out var uri);\n    }", 0)]
    public void The_guard_detects_a_link_parsed_outside_the_one_method(string source, int expected)
    {
        UrlParsedOutside(source, LinkParsingMethod).Count.ShouldBe(expected);
    }

    [TestCase("var link = ReadString(root, \"verification_uri\");", true)]
    [TestCase("const string Name = \"verification_uri\";", true)]
    [TestCase("const string Name = \"verification_uri_with_request\";", false)]
    public void The_guard_detects_the_plain_verification_link(string source, bool expected)
    {
        ReadsThePlainVerificationLink(source).ShouldBe(expected);
    }

    [Test]
    public void No_log_call_in_the_authorisation_files_formats_content()
    {
        var placeholders = Files()
            .SelectMany(path => LogViolations(File.ReadAllText(path), AuthorisationLogPlaceholders).Select(violation => $"{RepositoryPaths.Relative(path)}: {violation}"))
            .ToList();
        var arguments = Files()
            .SelectMany(path => LogArgumentsNamingContent(File.ReadAllText(path)).Select(name => $"{RepositoryPaths.Relative(path)}: {name}"))
            .ToList();

        placeholders.ShouldBeEmpty();
        arguments.ShouldBeEmpty();
    }

    [TestCase("logger.LogInformation(\"ended {UserCode}\", userCode);", "{UserCode}")]
    [TestCase("logger.LogInformation(\"ended {Host}\", host);", "{Host}")]
    [TestCase("logger.LogInformation(\"ended {DeviceCode}\", code);", "{DeviceCode}")]
    public void The_guard_detects_a_log_placeholder_that_formats_a_code_or_a_host(string source, string placeholder)
    {
        LogViolations(source, AuthorisationLogPlaceholders).ShouldBe([placeholder]);
    }

    [TestCase("logger.LogInformation(\"ended {Result}\", nonce);", "nonce")]
    [TestCase("logger.LogInformation(\"ended {Result}\", pending.DeviceCode);", "DeviceCode")]
    [TestCase("logger.LogInformation(\"ended {Result}\", start.UserCode);", "UserCode")]
    public void The_guard_detects_a_log_argument_that_names_a_code_or_the_nonce(string source, string name)
    {
        LogArgumentsNamingContent(source).ShouldBe([name]);
    }

    private static IEnumerable<string> Files() =>
        RepositoryPaths.ApiSourceFiles().Where(path => RepositoryPaths.Relative(path).Replace('\\', '/').StartsWith(Folder, StringComparison.Ordinal));

    private static Type BodyType(string name) =>
        typeof(DiscourseAuthorisationClient).GetNestedType(name, BindingFlags.NonPublic).ShouldNotBeNull();

    private static IReadOnlyList<string> PropertyNamesOf(Type type) =>
        type.GetProperties(BindingFlags.Instance | BindingFlags.Public).Select(property => property.Name).ToList();

    private static bool SetsAHeader(string source) => HeaderSet().IsMatch(StripComments(source));

    private static bool NamesAKeyOrClientIdHeader(string fileName, string source)
    {
        if (fileName is GuardHandlerFile or ConstantsFile)
        {
            return false;
        }

        var code = StripComments(source);
        return code.Contains("KeyHeader", StringComparison.Ordinal) || code.Contains(ClientIdHeaderConstant, StringComparison.Ordinal)
            || code.Contains("\"User-Api-Key\"", StringComparison.Ordinal) || code.Contains($"\"{ClientIdHeaderValue}\"", StringComparison.Ordinal);
    }

    private static IReadOnlyList<string> UrlParsedOutside(string source, string allowedMethod) =>
        LinesWithMethod(StripComments(source))
            .Where(entry => entry.Method != allowedMethod && UrlParsing().IsMatch(entry.Line))
            .Select(entry => entry.Line.Trim())
            .ToList();

    private static int RequestMessagesBuilt(string source) => RequestMessage().Matches(StripComments(source)).Count;

    private static bool ReadsThePlainVerificationLink(string source) => PlainVerificationLink().IsMatch(StripComments(source));

    private sealed record DeviceBodyWithAnExtraField(
        string ApplicationName, string ClientId, string Scopes, string PublicKey, string Nonce, string Padding, string Cookie);

    private sealed record PollBodyWithAnExtraField(string DeviceCode, string ClientId);

    [GeneratedRegex(@"\.\s*(?:Headers|DefaultRequestHeaders)\s*\.\s*(?:Add|TryAddWithoutValidation|Authorization|UserAgent|Accept|Remove|Clear)\b|\.\s*Headers\s*\.\s*Host\s*=(?!=)")]
    private static partial Regex HeaderSet();

    [GeneratedRegex(@"new\s+HttpRequestMessage\s*\(|HttpRequestMessage\s+\w+\s*=\s*new\s*\(|HttpRequestMessage\s+\w+\s*\([^)]*\)\s*=>\s*new\s*\(")]
    private static partial Regex RequestMessage();

    [GeneratedRegex(@"\bnew\s+Uri\s*\(|\bUri\s*\.\s*TryCreate\s*\(")]
    private static partial Regex UrlParsing();

    [GeneratedRegex("\"verification_uri\"")]
    private static partial Regex PlainVerificationLink();
}
