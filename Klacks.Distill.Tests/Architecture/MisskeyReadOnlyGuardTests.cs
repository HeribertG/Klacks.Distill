// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Mime;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Misskey;
using Klacks.Distill.Api.Infrastructure.Network;
using Klacks.Distill.Tests.Infrastructure;
using Shouldly;
using static Klacks.Distill.Tests.Architecture.ReadOnlyClientGuardRules;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The Misskey-specific read-only guards. Misskey reads are POST with a JSON body, so the safety lives in the body: the real
/// allow-list holds exactly six POST routes, each with a body rule, and the real request guard accepts exactly the bodies the client
/// sends. The notification list is proven by behaviour, not by source: a body without <c>markAsRead: false</c>, with
/// <c>markAsRead: true</c> (also as a duplicate key, whatever the order), with a token as <c>i</c> or with an unknown key is refused
/// before anything is sent. Source and reflection checks: no body record names <c>i</c> or can send <c>markAsRead</c> true, the token is
/// set only as a bearer header in the client, the tokenless meta and check methods take no token, the consent address is built only
/// from constants, the host and the session, only the client and the paths name an HTTP method, no log call formats content, and no
/// URL from an answer is requested. The checks every read-only client shares (one request message, no URL from an answer, log
/// placeholders, the named client, path literals, the methods of the case) run for Misskey in <see cref="ReadOnlyClientGuardTests"/>;
/// the state-changing routes of Misskey's documentation are kept out of the whole API source by <see cref="NoSendCodeGuardTests"/>.
/// Every guard that reads source text works on a function that takes the text, so each has a "detects" case with a deliberately bad
/// sample; the body checks have one against a lenient copy of the real rule.
/// </summary>
[TestFixture]
public partial class MisskeyReadOnlyGuardTests
{
    private const string Base = "https://misskey.example/";
    private const string SampleSession = "3f2b8c1e-5a4d-4e6f-9a7b-1c2d3e4f5a6b";
    private const string SampleId = "9abcdefghi";
    private const string Types = "[\"mention\",\"reply\",\"quote\"]";
    private const string ListBodyOk = "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":" + Types + "}";
    private const string ChatBodyOk = "{\"limit\":20,\"room\":false}";
    private const string MetaBodyOk = "{\"detail\":false}";
    private const string NoteBodyOk = "{\"noteId\":\"" + SampleId + "\"}";
    private const string MessageBodyOk = "{\"messageId\":\"" + SampleId + "\"}";
    private const string AuthorizeUrlOfMethod = "AuthorizeUrlOf";
    private const string AuthorizeUrlFormatValue = "https://{0}/miauth/{1}?name={2}&permission={3}";
    private const string AuthorizeUrlArguments =
        "host, session, Uri.EscapeDataString(MisskeyDefaults.ApplicationName), MisskeyDefaults.RequestedPermissions";
    private const string ServerInfoMethod = "ServerInfoOf";
    private const string PostMethodName = "PostAsync";
    private const int MinimumMisskeyFiles = 10;
    private const int MinimumBodyRecords = 5;

    private static readonly ReadOnlyClientGuardCase Misskey = ReadOnlyClientGuardCases.Misskey;

    private static readonly string[] MisskeyContentIdentifiers =
        ["session", "noteId", "messageId", "userId", "ownUserId", "sinceId", "untilId", "json", "path"];

    private static readonly string[] SendingMethods = ["GET", "PUT", "DELETE", "PATCH", "HEAD", "OPTIONS"];

    private static readonly IReadOnlyDictionary<string, Func<string, bool>> Placeholders =
        new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal) { [MisskeyApiPaths.SessionPlaceholder] = MisskeySession.IsSession };

    [Test]
    public void The_guard_sees_the_misskey_files()
    {
        var names = InfrastructureFiles().Select(path => Path.GetFileName(path)).ToList();

        names.Count.ShouldBeGreaterThan(MinimumMisskeyFiles);
        names.ShouldContain(Misskey.ClientFile);
        names.ShouldContain("MisskeyApiPaths.cs");
        names.ShouldContain("MisskeyAuthorisationService.cs");
        names.ShouldContain("MisskeyChatReader.cs");
        names.ShouldContain("MisskeyPass.cs");
    }

    [Test]
    public void The_allow_list_holds_exactly_six_post_routes_each_with_a_body_rule()
    {
        RouteProblems(MisskeyApiPaths.AllowList, Misskey.Templates).ShouldBeEmpty();
        MisskeyApiPaths.AllowList.MaxBodyBytes.ShouldBe(MisskeyApiConstants.MaxRequestBodyBytes);
        RoutesOf(MisskeyApiPaths.AllowList).Count.ShouldBe(Misskey.Templates.Count);
    }

    [Test]
    public void The_guard_detects_an_extra_route_a_get_route_and_a_missing_template()
    {
        var real = RoutesOf(MisskeyApiPaths.AllowList);
        var extra = real.Append(new AllowedRoute(HttpMethod.Post, "api/i/read-all", Body: RequestBodyRule.Empty));
        var swapped = real.Where(route => route.Template != MisskeyApiPaths.NoteShow)
            .Append(new AllowedRoute(HttpMethod.Get, MisskeyApiPaths.NoteShow));
        var missing = real.Where(route => route.Template != MisskeyApiPaths.NoteShow);

        RouteProblems(ListOf(extra), Misskey.Templates).ShouldNotBeEmpty();
        RouteProblems(ListOf(swapped), Misskey.Templates).ShouldNotBeEmpty();
        RouteProblems(ListOf(missing), Misskey.Templates).ShouldNotBeEmpty();
    }

    [Test]
    public void No_route_allows_a_method_other_than_post()
    {
        foreach (var template in Misskey.Templates)
        {
            var path = template.Replace(MisskeyApiPaths.SessionPlaceholder, SampleSession, StringComparison.Ordinal);
            MisskeyApiPaths.AllowList.IsAllowed(HttpMethod.Post, path).ShouldBeTrue(path);
            SendingMethods.Where(method => MisskeyApiPaths.AllowList.IsAllowed(new HttpMethod(method), path)).ShouldBeEmpty(path);
        }
    }

    [TestCase("POST")]
    [TestCase("PUT")]
    [TestCase("DELETE")]
    public void The_allow_list_refuses_to_be_built_with_a_body_less_or_write_route(string method)
    {
        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(new HttpMethod(method), MisskeyApiPaths.NoteShow)],
            new Dictionary<string, Func<string, bool>>(),
            _ => true,
            MisskeyApiConstants.MaxRequestBodyBytes));
    }

    [TestCaseSource(nameof(BodyCases))]
    public void The_real_allow_list_and_guard_accept_exactly_the_bodies_the_client_sends(string path, string? json, bool accepted)
    {
        PassesTheGuard(MisskeyApiPaths.AllowList, Post(path, json)).ShouldBe(accepted);
    }

    [TestCase("{\"limit\":50,\"includeTypes\":" + Types + "}")]
    [TestCase("{\"limit\":50,\"markAsRead\":true,\"includeTypes\":" + Types + "}")]
    [TestCase("{\"limit\":50,\"markAsRead\":\"false\",\"includeTypes\":" + Types + "}")]
    [TestCase("{\"limit\":50,\"markAsRead\":null,\"includeTypes\":" + Types + "}")]
    [TestCase("{\"limit\":50,\"markAsRead\":0,\"includeTypes\":" + Types + "}")]
    [TestCase("{\"limit\":50,\"markAsRead\":false,\"includeTypes\":" + Types + ",\"markAsRead\":true}")]
    [TestCase("{\"markAsRead\":true,\"limit\":50,\"markAsRead\":false,\"includeTypes\":" + Types + "}")]
    [TestCase("{\"limit\":50,\"markAsRead\":false,\"includeTypes\":" + Types + ",\"markAsRead\":false}")]
    [TestCase("{\"limit\":50,\"markAsRead\":false,\"includeTypes\":" + Types + ",\"mark\\u0041sRead\":true}")]
    public void The_notifications_route_refuses_a_body_without_mark_as_read_false(string json)
    {
        PassesTheGuard(MisskeyApiPaths.AllowList, Post(MisskeyApiPaths.Notifications, json)).ShouldBeFalse();
    }

    [Test]
    public void The_notifications_route_accepts_the_one_body_with_mark_as_read_false()
    {
        PassesTheGuard(MisskeyApiPaths.AllowList, Post(MisskeyApiPaths.Notifications, ListBodyOk)).ShouldBeTrue();
    }

    [Test]
    public void The_guard_detects_a_copy_of_the_rule_without_the_required_mark_as_read_key()
    {
        var withoutRequiredKey = new RequestBodyRule(
            MisskeyApiPaths.NotificationsBody.Properties,
            new HashSet<string>([MisskeyApiConstants.LimitField, MisskeyApiConstants.IncludeTypesField], StringComparer.Ordinal));
        const string missing = "{\"limit\":50,\"includeTypes\":" + Types + "}";

        PassesTheGuard(ListWith(withoutRequiredKey), Post(MisskeyApiPaths.Notifications, missing)).ShouldBeTrue();
        PassesTheGuard(MisskeyApiPaths.AllowList, Post(MisskeyApiPaths.Notifications, missing)).ShouldBeFalse();
    }

    [Test]
    public void The_guard_detects_a_copy_of_the_rule_that_takes_any_mark_as_read_value()
    {
        var properties = new Dictionary<string, Func<JsonElement, bool>>(MisskeyApiPaths.NotificationsBody.Properties, StringComparer.Ordinal)
        {
            [MisskeyApiConstants.MarkAsReadField] = _ => true,
        };
        var anyValue = new RequestBodyRule(properties, MisskeyApiPaths.NotificationsBody.Required);
        const string markedRead = "{\"limit\":50,\"markAsRead\":true,\"includeTypes\":" + Types + "}";

        PassesTheGuard(ListWith(anyValue), Post(MisskeyApiPaths.Notifications, markedRead)).ShouldBeTrue();
        PassesTheGuard(MisskeyApiPaths.AllowList, Post(MisskeyApiPaths.Notifications, markedRead)).ShouldBeFalse();
    }

    [TestCase("api/i")]
    [TestCase("api/i/read-all")]
    [TestCase("api/i/read-announcement")]
    [TestCase("api/i/revoke-token")]
    [TestCase("api/i/notifications/extra")]
    [TestCase("api/notifications/mark-all-as-read")]
    [TestCase("api/notifications/flush")]
    [TestCase("api/chat/read-all")]
    [TestCase("api/chat/messages/user-timeline")]
    [TestCase("api/chat/messages/room-timeline")]
    [TestCase("api/miauth/gen-token")]
    [TestCase("api/miauth/" + SampleSession)]
    [TestCase("api/meta/extra")]
    [TestCase("api/users/show")]
    [TestCase("api/notes/create")]
    [TestCase("meta")]
    public void A_path_outside_the_six_is_refused_even_with_a_body_that_fits_another_route(string path)
    {
        PassesTheGuard(MisskeyApiPaths.AllowList, Post(path, ListBodyOk)).ShouldBeFalse();
        PassesTheGuard(MisskeyApiPaths.AllowList, Post(path, "{\"limit\":1}")).ShouldBeFalse();
    }

    [TestCase("GET")]
    [TestCase("PUT")]
    [TestCase("DELETE")]
    [TestCase("PATCH")]
    [TestCase("HEAD")]
    public void A_method_other_than_post_is_refused_on_every_route(string method)
    {
        foreach (var template in Misskey.Templates)
        {
            var path = template.Replace(MisskeyApiPaths.SessionPlaceholder, SampleSession, StringComparison.Ordinal);
            var request = new HttpRequestMessage(new HttpMethod(method), Base + path);

            PassesTheGuard(MisskeyApiPaths.AllowList, request).ShouldBeFalse(path);
        }
    }

    [TestCase("api/i/notifications?markAsRead=false")]
    [TestCase("api/chat/history?limit=1")]
    [TestCase("api/meta?detail=false")]
    [TestCase("api/notes/show?noteId=" + SampleId)]
    [TestCase("api/miauth/" + SampleSession + "/check?x=1")]
    public void A_query_is_refused_on_every_route(string pathAndQuery)
    {
        var body = pathAndQuery.StartsWith("api/miauth", StringComparison.Ordinal) ? null : ListBodyOk;

        PassesTheGuard(MisskeyApiPaths.AllowList, Post(pathAndQuery, body)).ShouldBeFalse();
    }

    [Test]
    public void Only_the_client_and_the_paths_name_an_http_method()
    {
        var offenders = InfrastructureFiles()
            .Where(path => Path.GetFileName(path) != Misskey.ClientFile && Path.GetFileName(path) != "MisskeyApiPaths.cs"
                && MethodsOutside(File.ReadAllText(path), []).Count > 0)
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void No_body_record_in_the_folder_has_a_property_named_i_or_a_mark_as_read_true()
    {
        var offenders = InfrastructureFiles()
            .SelectMany(path => BodyShapeViolations(File.ReadAllText(path)).Select(violation => $"{RepositoryPaths.Relative(path)}: {violation}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("[JsonPropertyName(\"i\")] public string Token { get; }", "\"i\"")]
    [TestCase("private sealed record ListBody(string I, int Limit);", "property I")]
    [TestCase("private sealed record ListBody(int Limit, string? I);", "property I")]
    [TestCase("private sealed record ListBody(int Limit, int I);", "property I")]
    [TestCase("public string I { get; init; }", "property I")]
    [TestCase("public bool MarkAsRead => true;", "MarkAsRead is not fixed to false")]
    [TestCase("private sealed record ListBody(int Limit, bool MarkAsRead);", "MarkAsRead is not fixed to false")]
    [TestCase("public bool MarkAsRead { get; init; }", "MarkAsRead is not fixed to false")]
    [TestCase("var json = \"{\\\"markAsRead\\\":true}\";", "markAsRead true")]
    [TestCase("var json = \"markAsRead: true\";", "markAsRead true")]
    public void The_guard_detects_a_bad_body_shape(string source, string expected)
    {
        BodyShapeViolations(source).ShouldContain(expected);
    }

    [TestCase("[JsonPropertyName(MisskeyApiConstants.MarkAsReadField)]\npublic bool MarkAsRead => false;")]
    [TestCase("private sealed record ListBody(int Limit, string? SinceId);")]
    [TestCase("[JsonPropertyName(MisskeyApiConstants.RoomField)]\npublic bool Room => false;")]
    [TestCase("internal const string MarkAsReadField = \"markAsRead\";")]
    [TestCase("// public bool MarkAsRead => true;")]
    public void The_guard_accepts_the_shapes_the_client_uses(string source)
    {
        BodyShapeViolations(source).ShouldBeEmpty();
    }

    [Test]
    public void Every_body_record_of_the_client_names_only_properties_of_a_body_rule()
    {
        var names = BodyPropertyNames(typeof(MisskeyApiClient));

        BodyRecordsOf(typeof(MisskeyApiClient)).Count().ShouldBeGreaterThanOrEqualTo(MinimumBodyRecords);
        names.Where(name => !RuleKeys().Contains(name, StringComparer.Ordinal)).ShouldBeEmpty();
        names.ShouldNotContain("i");
        names.ShouldContain(MisskeyApiConstants.MarkAsReadField);
    }

    [Test]
    public void The_guard_detects_a_body_record_with_a_token_property()
    {
        BodyPropertyNames(typeof(BadBodyHolder)).Where(name => !RuleKeys().Contains(name, StringComparer.Ordinal)).ShouldBe(["i"]);
    }

    [Test]
    public void The_token_is_set_only_as_a_bearer_header_in_the_client()
    {
        var users = InfrastructureFiles().Where(path => NamesACredential(File.ReadAllText(path))).Select(path => Path.GetFileName(path)).ToList();
        var client = File.ReadAllText(PathOf(Misskey, Misskey.ClientFile));
        var constants = File.ReadAllText(PathOf(Misskey, Misskey.ConstantsFile));

        users.Order().ShouldBe([Misskey.ClientFile, Misskey.ConstantsFile]);
        AuthorizationAssignments(client).ShouldBe(["new AuthenticationHeaderValue(MisskeyApiConstants.BearerScheme, token)"]);
        HeaderAdditions(client).ShouldBeEmpty();
        constants.ShouldContain("BearerScheme = \"Bearer\"");
        InfrastructureFiles().Where(path => HoldsCookieOrQueryToken(File.ReadAllText(path))).ShouldBeEmpty();
        TokenInBody(client).ShouldBeEmpty();
        StringContentArguments(client).ShouldBe(["json"]);
    }

    [TestCase("request.Headers.Authorization = new AuthenticationHeaderValue(\"Bearer\", token);")]
    [TestCase("request.Headers.Add(\"Authorization\", token);")]
    [TestCase("client.DefaultRequestHeaders.Authorization = value;")]
    [TestCase("var scheme = MisskeyApiConstants.BearerScheme;")]
    public void The_guard_detects_a_credential_outside_the_client(string source)
    {
        NamesACredential(source).ShouldBeTrue();
    }

    [TestCase("request.Headers.Authorization = new AuthenticationHeaderValue(MisskeyApiConstants.BearerScheme, token);\nrequest.Headers.Authorization = x;", 2)]
    [TestCase("request.Headers.Authorization = new AuthenticationHeaderValue(MisskeyApiConstants.BearerScheme, token);", 1)]
    public void The_guard_counts_the_authorization_assignments(string source, int expected)
    {
        AuthorizationAssignments(source).Count.ShouldBe(expected);
    }

    [TestCase("Serialize(new ListBody(limit, token, untilId))")]
    [TestCase("Serialize(new NoteBody(noteId, Token))")]
    [TestCase("JsonSerializer.Serialize(new MessageBody(messageId, accessToken))")]
    public void The_guard_detects_a_token_in_a_body(string source)
    {
        TokenInBody(source).ShouldNotBeEmpty();
    }

    [TestCase("Serialize(new ListBody(limit, sinceId, untilId))")]
    [TestCase("Serialize(new MetaBody())")]
    public void The_guard_accepts_a_body_without_a_token(string source)
    {
        TokenInBody(source).ShouldBeEmpty();
    }

    [TestCase("request.Content = new StringContent(token, Encoding.UTF8, MediaTypeNames.Application.Json);", "token")]
    [TestCase("request.Content = new StringContent($\"i={token}\");", "$\"i={token}\"")]
    public void The_guard_detects_a_string_content_that_is_not_the_checked_json(string source, string expected)
    {
        StringContentArguments(source).ShouldBe([expected]);
    }

    [Test]
    public void The_meta_and_check_methods_take_no_token_parameter()
    {
        var methods = new[] { "MetaAsync", "ProbeAsync", "CheckAsync" }
            .Select(name => typeof(MisskeyApiClient).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!)
            .ToList();
        var tokenMethods = new[] { "ListAsync", "ChatHistoryAsync", "NoteAsync", "ChatMessageAsync" }
            .Select(name => typeof(MisskeyApiClient).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!)
            .ToList();

        methods.ShouldAllBe(method => TokenParameters(method).Count == 0);
        tokenMethods.ShouldAllBe(method => TokenParameters(method).Count == 1);
    }

    [Test]
    public void The_guard_detects_a_tokenless_method_that_takes_a_token()
    {
        TokenParameters(typeof(BadClient).GetMethod(nameof(BadClient.MetaAsync))!).Select(parameter => parameter.Name).ShouldBe(["token"]);
        TokenParameters(typeof(BadClient).GetMethod(nameof(BadClient.CheckAsync))!).Select(parameter => parameter.Name).ShouldBe(["accessToken"]);
    }

    [Test]
    public void The_requested_permissions_are_exactly_read_notifications_and_read_chat()
    {
        MisskeyDefaults.RequestedPermissions.ShouldBe("read:notifications,read:chat");
        MisskeyDefaults.ApplicationName.ShouldBe("Klacks Distill (read-only)");
    }

    [Test]
    public void The_authorize_url_is_built_only_from_constants_host_and_session()
    {
        var service = File.ReadAllText(PathOf(Misskey, "MisskeyAuthorisationService.cs"));

        AuthorizeUrlProblems(service).ShouldBeEmpty();
        InfrastructureFiles().Where(path => Path.GetFileName(path) is not ("MisskeyAuthorisationService.cs" or "MisskeyApiPaths.cs")
            && MiAuthPath().IsMatch(StripComments(File.ReadAllText(path)))).ShouldBeEmpty();
        InfrastructureFiles().Where(path => CallbackOrIcon().IsMatch(StripComments(File.ReadAllText(path)))).ShouldBeEmpty();
    }

    [TestCase(AuthorizeUrlFormatValue, "AuthorizeUrlOf(string host, string session)", AuthorizeUrlArguments, false)]
    [TestCase(AuthorizeUrlFormatValue, "AuthorizeUrlOf(string host, string session)", "host, session, Uri.EscapeDataString(MisskeyDefaults.ApplicationName), handedOut.Token", true)]
    [TestCase(AuthorizeUrlFormatValue, "AuthorizeUrlOf(MisskeyServerInfo info, string session)", "info.Uri, session, Uri.EscapeDataString(MisskeyDefaults.ApplicationName), MisskeyDefaults.RequestedPermissions", true)]
    [TestCase(AuthorizeUrlFormatValue, "Other(string host, string session)", AuthorizeUrlArguments, true)]
    [TestCase(AuthorizeUrlFormatValue + "&callback={4}", "AuthorizeUrlOf(string host, string session)", AuthorizeUrlArguments, true)]
    [TestCase(AuthorizeUrlFormatValue + "&icon={4}", "AuthorizeUrlOf(string host, string session)", AuthorizeUrlArguments, true)]
    [TestCase("http://{0}/miauth/{1}?name={2}&permission={3}", "AuthorizeUrlOf(string host, string session)", AuthorizeUrlArguments, true)]
    public void The_guard_detects_an_authorize_url_built_from_anything_else(string format, string signature, string arguments, bool problem)
    {
        var source = $"    private const string AuthorizeUrlFormat = \"{format}\";\n\n"
            + $"    private static string {signature} =>\n        string.Format(\n            CultureInfo.InvariantCulture, AuthorizeUrlFormat,\n            {arguments});\n";

        (AuthorizeUrlProblems(source).Count > 0).ShouldBe(problem);
    }

    [Test]
    public void No_log_call_formats_a_host_name_id_session_token_body_or_text()
    {
        var placeholders = InfrastructureFiles()
            .SelectMany(path => LogViolations(File.ReadAllText(path), Misskey.ExtraLogPlaceholders)
                .Select(violation => $"{RepositoryPaths.Relative(path)}: {violation}"))
            .ToList();
        var arguments = InfrastructureFiles()
            .SelectMany(path => LogArgumentsNamingContent(File.ReadAllText(path), MisskeyContentIdentifiers)
                .Select(name => $"{RepositoryPaths.Relative(path)}: {name}"))
            .ToList();

        placeholders.ShouldBeEmpty();
        arguments.ShouldBeEmpty();
    }

    [TestCase("logger.LogInformation(\"read {Result}\", session);", "session")]
    [TestCase("logger.LogInformation(\"read {Result}\", pending.Session);", "Session")]
    [TestCase("logger.LogInformation(\"read {Result}\", noteId);", "noteId")]
    [TestCase("logger.LogInformation(\"read {Result}\", messageId);", "messageId")]
    [TestCase("logger.LogInformation(\"read {Result}\", handedOut.UserId);", "UserId")]
    [TestCase("logger.LogInformation(\"read {Result}\", json);", "json")]
    [TestCase("logger.LogInformation(\"read {Result}\", token);", "token")]
    [TestCase("logger.LogInformation(\"read {Result}\", host);", "host")]
    public void The_guard_detects_a_log_argument_that_names_misskey_content(string source, string expected)
    {
        LogArgumentsNamingContent(source, MisskeyContentIdentifiers).ShouldBe([expected]);
    }

    [Test]
    public void No_url_from_an_answer_is_requested()
    {
        var client = File.ReadAllText(PathOf(Misskey, Misskey.ClientFile));
        var constants = File.ReadAllText(PathOf(Misskey, Misskey.ConstantsFile));

        UriPropertyUsers(client).ShouldBe([ServerInfoMethod]);
        InfrastructureFiles().Where(path => Path.GetFileName(path) is not ("MisskeyApiClient.cs" or "MisskeyApiConstants.cs")
            && UriPropertyUsers(File.ReadAllText(path)).Count > 0).ShouldBeEmpty();
        UrlConstants(constants).ShouldBe(["UriProperty"]);
        CallersOf(client, BuildUriMethod).ShouldBe([PostMethodName]);
        BuildUriCalls(client).ShouldBe(["BuildUri(host, path)"]);
    }

    [TestCase(ServerInfoMethod)]
    [TestCase("Follow")]
    [TestCase("PostAsync")]
    public void The_guard_names_the_method_that_reads_the_uri_property(string method)
    {
        var source = $"    private static void {method}(JsonElement r)\n    {{\n        var v = Read(r, MisskeyApiConstants.UriProperty);\n    }}\n";

        UriPropertyUsers(source).ShouldBe([method]);
    }

    [TestCase("internal const string AvatarUrlProperty = \"avatarUrl\";", "AvatarUrlProperty")]
    [TestCase("internal const string UrlProperty = \"url\";", "UrlProperty")]
    [TestCase("internal const string UriProperty = \"uri\";\ninternal const string InstanceUri = \"x\";", "UriProperty")]
    public void The_guard_detects_a_url_property_constant(string source, string expectedFirst)
    {
        UrlConstants(source)[0].ShouldBe(expectedFirst);
    }

    [TestCase("var uri = BuildUri(next, path);", "BuildUri(next, path)")]
    [TestCase("var uri = BuildUri(host, answer.Uri);", "BuildUri(host, answer.Uri)")]
    public void The_guard_detects_a_uri_built_from_an_answer(string source, string expected)
    {
        BuildUriCalls(source).ShouldBe([expected]);
    }

    private static IEnumerable<TestCaseData> BodyCases()
    {
        yield return Body(MisskeyApiPaths.Notifications, ListBodyOk, true);
        yield return Body(MisskeyApiPaths.Notifications, "{\"limit\":1,\"markAsRead\":false,\"includeTypes\":" + Types + "}", true);
        yield return Body(MisskeyApiPaths.Notifications, "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":" + Types + ",\"sinceId\":\"" + SampleId + "\"}", true);
        yield return Body(MisskeyApiPaths.Notifications, "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":" + Types + ",\"sinceId\":\"" + SampleId + "\",\"untilId\":\"" + SampleId + "\"}", true);
        yield return Body(MisskeyApiPaths.Notifications, "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":" + Types + ",\"i\":\"0123456789abcdef0123456789abcdef\"}", false);
        yield return Body(MisskeyApiPaths.Notifications, "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":" + Types + ",\"excludeTypes\":[\"follow\"]}", false);
        yield return Body(MisskeyApiPaths.Notifications, "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":" + Types + ",\"sinceDate\":1}", false);
        yield return Body(MisskeyApiPaths.Notifications, "{\"limit\":50,\"markAsRead\":false}", false);
        yield return Body(MisskeyApiPaths.Notifications, "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":[\"mention\",\"reply\",\"quote\",\"reaction\"]}", false);
        yield return Body(MisskeyApiPaths.Notifications, "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":[\"quote\",\"reply\",\"mention\"]}", false);
        yield return Body(MisskeyApiPaths.Notifications, "{\"markAsRead\":false,\"includeTypes\":" + Types + "}", false);
        yield return Body(MisskeyApiPaths.Notifications, "{\"limit\":0,\"markAsRead\":false,\"includeTypes\":" + Types + "}", false);
        yield return Body(MisskeyApiPaths.Notifications, "{\"limit\":51,\"markAsRead\":false,\"includeTypes\":" + Types + "}", false);
        yield return Body(MisskeyApiPaths.Notifications, "{\"limit\":\"50\",\"markAsRead\":false,\"includeTypes\":" + Types + "}", false);
        yield return Body(MisskeyApiPaths.Notifications, "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":" + Types + ",\"sinceId\":\"short\"}", false);
        yield return Body(MisskeyApiPaths.Notifications, "{}", false);
        yield return Body(MisskeyApiPaths.Notifications, "[]", false);
        yield return Body(MisskeyApiPaths.Notifications, null, false);
        yield return Body(MisskeyApiPaths.ChatHistory, ChatBodyOk, true);
        yield return Body(MisskeyApiPaths.ChatHistory, "{\"limit\":1,\"room\":false}", true);
        yield return Body(MisskeyApiPaths.ChatHistory, "{\"limit\":20,\"room\":true}", false);
        yield return Body(MisskeyApiPaths.ChatHistory, "{\"limit\":20}", false);
        yield return Body(MisskeyApiPaths.ChatHistory, "{\"room\":false}", false);
        yield return Body(MisskeyApiPaths.ChatHistory, "{\"limit\":21,\"room\":false}", false);
        yield return Body(MisskeyApiPaths.ChatHistory, "{\"limit\":20,\"room\":false,\"i\":\"0123456789abcdef0123456789abcdef\"}", false);
        yield return Body(MisskeyApiPaths.ChatHistory, "{\"limit\":20,\"room\":false,\"room\":true}", false);
        yield return Body(MisskeyApiPaths.Meta, MetaBodyOk, true);
        yield return Body(MisskeyApiPaths.Meta, "{\"detail\":true}", false);
        yield return Body(MisskeyApiPaths.Meta, "{}", false);
        yield return Body(MisskeyApiPaths.Meta, "{\"detail\":false,\"i\":\"0123456789abcdef0123456789abcdef\"}", false);
        yield return Body(MisskeyApiPaths.NoteShow, NoteBodyOk, true);
        yield return Body(MisskeyApiPaths.NoteShow, "{\"noteId\":\"x\"}", false);
        yield return Body(MisskeyApiPaths.NoteShow, "{\"noteId\":\"" + SampleId + "\",\"i\":\"0123456789abcdef0123456789abcdef\"}", false);
        yield return Body(MisskeyApiPaths.NoteShow, "{}", false);
        yield return Body(MisskeyApiPaths.ChatMessageShow, MessageBodyOk, true);
        yield return Body(MisskeyApiPaths.ChatMessageShow, "{\"messageId\":\"x\"}", false);
        yield return Body(MisskeyApiPaths.ChatMessageShow, "{\"messageId\":\"" + SampleId + "\",\"i\":\"0123456789abcdef0123456789abcdef\"}", false);
        yield return Body(MisskeyApiPaths.CheckTemplate.Replace(MisskeyApiPaths.SessionPlaceholder, SampleSession, StringComparison.Ordinal), null, true);
        yield return Body(MisskeyApiPaths.CheckTemplate.Replace(MisskeyApiPaths.SessionPlaceholder, SampleSession, StringComparison.Ordinal), "{}", false);
        yield return Body(MisskeyApiPaths.CheckTemplate.Replace(MisskeyApiPaths.SessionPlaceholder, SampleSession, StringComparison.Ordinal), "{\"i\":\"x\"}", false);
        yield return Body(MisskeyApiPaths.CheckTemplate.Replace(MisskeyApiPaths.SessionPlaceholder, "not-a-session", StringComparison.Ordinal), null, false);
        yield return Body(MisskeyApiPaths.CheckTemplate.Replace(MisskeyApiPaths.SessionPlaceholder, SampleSession.ToUpperInvariant(), StringComparison.Ordinal), null, false);
    }

    private static TestCaseData Body(string path, string? json, bool accepted) =>
        new TestCaseData(path, json, accepted).SetArgDisplayNames(path, json ?? "(no content)", accepted ? "accepted" : "refused");

    private static IEnumerable<string> InfrastructureFiles() =>
        FilesOf(Misskey).Where(path => RepositoryPaths.Relative(path).Replace('\\', '/').StartsWith(Misskey.Folder, StringComparison.Ordinal));

    private static HttpRequestMessage Post(string path, string? json)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Base + path);
        if (json is not null)
        {
            request.Content = new StringContent(json, Encoding.UTF8, MediaTypeNames.Application.Json);
        }

        return request;
    }

    private static bool PassesTheGuard(ReadOnlyHttpAllowList allowList, HttpRequestMessage request)
    {
        using var inner = new FakeMisskeyHttpHandler();
        using var guard = new ReadOnlyRequestGuardHandler(allowList, MisskeyApiPaths.NoQueryKeys) { InnerHandler = inner };
        using var invoker = new HttpMessageInvoker(guard, disposeHandler: false);
        using var owned = request;
        try
        {
            invoker.SendAsync(owned, CancellationToken.None).GetAwaiter().GetResult().Dispose();
            return true;
        }
        catch (ReadOnlyRequestRefusedException)
        {
            return false;
        }
    }

    private static ReadOnlyHttpAllowList ListWith(RequestBodyRule notificationsRule) =>
        new(
            [new AllowedRoute(HttpMethod.Post, MisskeyApiPaths.Notifications, Body: notificationsRule)],
            Placeholders,
            MastodonApiPaths.IsNormalisedHost,
            MisskeyApiConstants.MaxRequestBodyBytes);

    private static ReadOnlyHttpAllowList ListOf(IEnumerable<AllowedRoute> routes) =>
        new(routes, Placeholders, MastodonApiPaths.IsNormalisedHost, MisskeyApiConstants.MaxRequestBodyBytes);

    private static IReadOnlyList<AllowedRoute> RoutesOf(ReadOnlyHttpAllowList allowList) =>
        (AllowedRoute[])typeof(ReadOnlyHttpAllowList)
            .GetField("_routes", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(allowList)!;

    private static IReadOnlyList<string> RouteProblems(ReadOnlyHttpAllowList allowList, IReadOnlyList<string> expectedTemplates)
    {
        var routes = RoutesOf(allowList);
        var problems = new List<string>();
        if (routes.Count != expectedTemplates.Count)
        {
            problems.Add($"route count {routes.Count}");
        }

        problems.AddRange(routes.Where(route => route.Method != HttpMethod.Post).Select(route => $"not POST: {route.Template}"));
        problems.AddRange(routes.Where(route => route.Body is null).Select(route => $"no body rule: {route.Template}"));
        problems.AddRange(routes.Where(route => route.Query is not null).Select(route => $"query rule: {route.Template}"));
        problems.AddRange(routes.Where(route => !expectedTemplates.Contains(route.Template, StringComparer.Ordinal))
            .Select(route => $"unexpected: {route.Template}"));
        problems.AddRange(expectedTemplates.Where(template => routes.All(route => route.Template != template)).Select(template => $"missing: {template}"));
        return problems;
    }

    private static IEnumerable<string> RuleKeys() =>
        new[]
        {
            MisskeyApiPaths.MetaBody, MisskeyApiPaths.NotificationsBody, MisskeyApiPaths.ChatHistoryBody, MisskeyApiPaths.NoteShowBody,
            MisskeyApiPaths.ChatMessageShowBody,
        }.SelectMany(rule => rule.Properties.Keys).Distinct(StringComparer.Ordinal);

    private static IEnumerable<Type> BodyRecordsOf(Type owner) =>
        owner.GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public)
            .Where(type => type.Name.EndsWith("Body", StringComparison.Ordinal));

    private static IReadOnlyList<string> BodyPropertyNames(Type owner) =>
        BodyRecordsOf(owner)
            .SelectMany(type => type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            .Select(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? property.Name)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    private static IReadOnlyList<ParameterInfo> TokenParameters(MethodInfo method) =>
        method.GetParameters()
            .Where(parameter => parameter.ParameterType != typeof(CancellationToken)
                && parameter.Name!.Contains("token", StringComparison.OrdinalIgnoreCase))
            .ToList();

    private static IReadOnlyList<string> BodyShapeViolations(string source)
    {
        var code = StripComments(source);
        var violations = new List<string>();
        if (code.Contains("\"i\"", StringComparison.Ordinal))
        {
            violations.Add("\"i\"");
        }

        if (PropertyNamedI().IsMatch(code))
        {
            violations.Add("property I");
        }

        if (MarkAsReadNotFalse().IsMatch(code))
        {
            violations.Add("MarkAsRead is not fixed to false");
        }

        if (MarkAsReadTrue().IsMatch(code))
        {
            violations.Add("markAsRead true");
        }

        return violations;
    }

    private static bool NamesACredential(string source) => CredentialUse().IsMatch(StripComments(source));

    private static bool HoldsCookieOrQueryToken(string source) =>
        CookieOrQueryToken().IsMatch(StripComments(source));

    private static IReadOnlyList<string> AuthorizationAssignments(string source) =>
        AuthorizationAssignment().Matches(StripComments(source)).Select(match => match.Groups["value"].Value.Trim()).ToList();

    private static IReadOnlyList<string> HeaderAdditions(string source) =>
        HeaderAdd().Matches(StripComments(source)).Select(match => match.Value).ToList();

    private static IReadOnlyList<string> TokenInBody(string source) =>
        BodyConstruction().Matches(StripComments(source))
            .Where(match => TokenWord().IsMatch(match.Groups["args"].Value))
            .Select(match => match.Value)
            .ToList();

    private static IReadOnlyList<string> StringContentArguments(string source) =>
        StringContentConstruction().Matches(StripComments(source)).Select(match => match.Groups["first"].Value.Trim()).ToList();

    private static IReadOnlyList<string> AuthorizeUrlProblems(string source)
    {
        var code = StripComments(source);
        var problems = new List<string>();
        var format = AuthorizeUrlFormatConstant().Match(code);
        if (!format.Success || !string.Equals(format.Groups["value"].Value, AuthorizeUrlFormatValue, StringComparison.Ordinal))
        {
            problems.Add("format");
        }

        var method = string.Join('\n', LinesWithMethod(code).Where(entry => entry.Method == AuthorizeUrlOfMethod).Select(entry => entry.Line));
        var call = AuthorizeUrlFormatCall().Match(method);
        if (!call.Success || !string.Equals(Collapse(call.Groups["arguments"].Value), AuthorizeUrlArguments, StringComparison.Ordinal))
        {
            problems.Add("arguments");
        }

        return problems;
    }

    private static string Collapse(string text) => Whitespace().Replace(text, " ").Trim();

    private static IReadOnlyList<string> UriPropertyUsers(string source) =>
        LinesWithMethod(StripComments(source))
            .Where(entry => entry.Method.Length > 0 && entry.Line.Contains("MisskeyApiConstants.UriProperty", StringComparison.Ordinal))
            .Select(entry => entry.Method)
            .Distinct()
            .ToList();

    private static IReadOnlyList<string> UrlConstants(string source) =>
        UrlConstant().Matches(StripComments(source)).Select(match => match.Groups["name"].Value).ToList();

    private static IReadOnlyList<string> BuildUriCalls(string source) =>
        BuildUriCall().Matches(StripComments(source)).Select(match => Collapse(match.Value)).ToList();

    private sealed class BadBodyHolder
    {
        public sealed record AnotherBody(
            [property: JsonPropertyName("limit")] int Limit,
            [property: JsonPropertyName("i")] string Token);
    }

    private sealed class BadClient
    {
        public Task MetaAsync(string host, string token, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task CheckAsync(string host, string session, string accessToken, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    [GeneratedRegex(@"\b(?:string|int|long|bool|object)\??\s+I\s*(?:[,)=;{]|=>)")]
    private static partial Regex PropertyNamedI();

    [GeneratedRegex(@"\bMarkAsRead\b(?!\s*=>\s*false\s*;)")]
    private static partial Regex MarkAsReadNotFalse();

    [GeneratedRegex(@"markAsRead\W{0,3}\s*[:=]\s*true", RegexOptions.IgnoreCase)]
    private static partial Regex MarkAsReadTrue();

    [GeneratedRegex("\\.Authorization\\b|\\bAuthenticationHeaderValue\\b|\"Authorization\"|\\bBearerScheme\\b|\"Bearer\"", RegexOptions.IgnoreCase)]
    private static partial Regex CredentialUse();

    [GeneratedRegex("\"Cookie\"|\"Set-Cookie\"|\\baccess_token=|\\btoken=|[?&]i=", RegexOptions.IgnoreCase)]
    private static partial Regex CookieOrQueryToken();

    [GeneratedRegex(@"\.Headers\s*\.\s*Authorization\s*=\s*(?<value>[^;]+);")]
    private static partial Regex AuthorizationAssignment();

    [GeneratedRegex(@"\.Headers\s*\.\s*(?:TryAddWithoutValidation|Add)\s*\(|\bDefaultRequestHeaders\b")]
    private static partial Regex HeaderAdd();

    [GeneratedRegex(@"new\s+\w*Body\s*\((?<args>[^;]*?)\)\s*\)")]
    private static partial Regex BodyConstruction();

    [GeneratedRegex(@"token", RegexOptions.IgnoreCase)]
    private static partial Regex TokenWord();

    [GeneratedRegex(@"new\s+StringContent\s*\(\s*(?<first>[^,)]+?)\s*[,)]")]
    private static partial Regex StringContentConstruction();

    [GeneratedRegex("AuthorizeUrlFormat\\s*=\\s*\"(?<value>[^\"]*)\"")]
    private static partial Regex AuthorizeUrlFormatConstant();

    [GeneratedRegex(@"string\s*\.\s*Format\s*\(\s*CultureInfo\.InvariantCulture\s*,\s*AuthorizeUrlFormat\s*,(?<arguments>[^;]*?)\)\s*;", RegexOptions.Singleline)]
    private static partial Regex AuthorizeUrlFormatCall();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex("miauth/", RegexOptions.IgnoreCase)]
    private static partial Regex MiAuthPath();

    [GeneratedRegex("callback|\\bicon\\b", RegexOptions.IgnoreCase)]
    private static partial Regex CallbackOrIcon();

    [GeneratedRegex(@"const\s+string\s+(?<name>\w*(?:Url|Uri)\w*)\s*=", RegexOptions.IgnoreCase)]
    private static partial Regex UrlConstant();

    [GeneratedRegex(@"(?<!\bUri\s+)\bBuildUri\s*\((?<args>[^)]*)\)")]
    private static partial Regex BuildUriCall();
}
