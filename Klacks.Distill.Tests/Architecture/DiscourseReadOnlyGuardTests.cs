// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Infrastructure.Discourse;
using Klacks.Distill.Api.Infrastructure.Network;
using Klacks.Distill.Tests.Infrastructure;
using Shouldly;
using static Klacks.Distill.Tests.Architecture.ReadOnlyClientGuardRules;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The Discourse-specific read-only guards: the read client may call exactly three paths, all with GET; the notification list is
/// only accepted with <c>silent=true</c>, the four addressed types and a page start, and never with <c>recent</c>, <c>username</c>,
/// <c>filter</c> or a repeated key (checked through the real allow-list and the real request guard); no file of the read code names
/// a write method or spells a forbidden query or the notification list's own next-page address; the key is set as the one
/// <c>User-Api-Key</c> header in the client and nowhere else; and no log call formats content. The checks every read-only client
/// shares run for Discourse in <see cref="ReadOnlyClientGuardTests"/>, the device authorisation has its own guard
/// (<see cref="DiscourseAuthorisationGuardTests"/>). Every guard that reads source text works on a function that takes the text, so
/// each has a "detects" case with a deliberately bad sample.
/// </summary>
[TestFixture]
public partial class DiscourseReadOnlyGuardTests
{
    private const string SamplePostId = "50001";
    private const string SampleListUrl = "https://forum.example/notifications.json";
    private const string AllowedTypes = "mentioned%2Creplied%2Cquoted%2Cprivate_message";
    private const string AllowedQuery = "filter_by_types=" + AllowedTypes + "&limit=60&silent=true";
    private const string KeyHeaderConstant = "DiscourseApiConstants.KeyHeader";
    private const string KeyHeaderValue = "User-Api-Key";
    private const int MinimumReadFiles = 8;

    private static readonly ReadOnlyClientGuardCase Discourse = ReadOnlyClientGuardCases.Discourse;

    private static readonly string[] KeyHeaderFiles = ["DiscourseApiClient.cs", "DiscourseApiConstants.cs", "DiscourseAuthorisationGuardHandler.cs"];

    private static readonly string[] SendingMethods = ["POST", "PUT", "DELETE", "PATCH", "HEAD", "OPTIONS"];

    [Test]
    public void The_guard_sees_the_discourse_read_files()
    {
        ReadFiles().Count().ShouldBeGreaterThan(MinimumReadFiles);
        ReadFiles().Select(path => Path.GetFileName(path)).ShouldContain(Discourse.ClientFile);
        ReadFiles().Select(path => Path.GetFileName(path)).ShouldContain("DiscourseChatReader.cs");
    }

    [Test]
    public void The_read_client_allows_exactly_three_get_templates()
    {
        DiscourseApiPaths.Templates.ShouldBe(Discourse.Templates, ignoreOrder: true);
        foreach (var template in DiscourseApiPaths.Templates)
        {
            var path = template.Replace("{post}", SamplePostId, StringComparison.Ordinal);
            DiscourseApiPaths.AllowList.IsAllowed(HttpMethod.Get, path).ShouldBeTrue(path);
            NonGetMethodsAllowed(DiscourseApiPaths.AllowList, path).ShouldBeEmpty(path);
        }
    }

    [TestCase("POST")]
    [TestCase("PUT")]
    [TestCase("DELETE")]
    public void The_allow_list_refuses_to_be_built_with_a_write_route(string method)
    {
        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, "notifications.json"), new AllowedRoute(new HttpMethod(method), "notifications.json")],
            new Dictionary<string, Func<string, bool>>(),
            _ => true));
    }

    [TestCase("limit=60&silent=true&filter_by_types=" + AllowedTypes, true)]
    [TestCase(AllowedQuery, true)]
    [TestCase(AllowedQuery + "&offset=0", true)]
    [TestCase(AllowedQuery + "&offset=60", true)]
    [TestCase(AllowedQuery + "&offset=120", true)]
    [TestCase("filter_by_types=" + AllowedTypes + "&limit=60", false)]
    [TestCase("filter_by_types=" + AllowedTypes + "&limit=60&silent=false", false)]
    [TestCase("filter_by_types=" + AllowedTypes + "&limit=60&silent=", false)]
    [TestCase("limit=60&silent=true", false)]
    [TestCase("filter_by_types=" + AllowedTypes + "&silent=true", false)]
    [TestCase(AllowedQuery + "&recent=true", false)]
    [TestCase(AllowedQuery + "&username=owner", false)]
    [TestCase(AllowedQuery + "&filter=unread", false)]
    [TestCase(AllowedQuery + "&offset=61", false)]
    [TestCase(AllowedQuery + "&offset=180", false)]
    [TestCase(AllowedQuery + "&silent=true", false)]
    [TestCase("filter_by_types=mentioned&limit=60&silent=true", false)]
    [TestCase("filter_by_types=" + AllowedTypes + "&limit=1000&silent=true", false)]
    [TestCase("")]
    public void The_notification_route_requires_silent_true_and_refuses_recent_username_and_filter(string query, bool accepted = false)
    {
        PassesTheGuard(DiscourseApiPaths.AllowList, DiscourseApiPaths.NoQueryKeys, SampleListUrl + (query.Length > 0 ? "?" + query : string.Empty))
            .ShouldBe(accepted);
    }

    [TestCase(AllowedQuery + "&recent=true")]
    [TestCase(AllowedQuery + "&username=owner")]
    [TestCase(AllowedQuery + "&filter=unread")]
    [TestCase("limit=60")]
    public void The_guard_detects_a_list_route_without_its_own_query_rule(string query)
    {
        var lenient = new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, DiscourseApiPaths.Notifications)],
            new Dictionary<string, Func<string, bool>>(),
            _ => true);
        var keys = new HashSet<string>(StringComparer.Ordinal) { "recent", "username", "filter", "limit", "silent", "filter_by_types" };

        PassesTheGuard(lenient, keys, SampleListUrl + "?" + query).ShouldBeTrue();
    }

    [Test]
    public void The_read_files_never_name_a_post_put_or_delete_method()
    {
        var offenders = ReadFiles()
            .Where(path => !IsMethodPolicingFile(path) && NamesAWriteMethod(File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("var r = new HttpRequestMessage(HttpMethod.Post, uri);")]
    [TestCase("var r = new HttpRequestMessage(HttpMethod.Put, uri);")]
    [TestCase("var r = new HttpRequestMessage(HttpMethod.Delete, uri);")]
    [TestCase("var r = new HttpRequestMessage(HttpMethod.Patch, uri);")]
    [TestCase("var r = new HttpRequestMessage(new HttpMethod(\"POST\"), uri);")]
    [TestCase("request.Method = method;")]
    [TestCase("await client.PostAsync(uri, content);")]
    [TestCase("await client.PutAsJsonAsync(uri, body);")]
    [TestCase("await client.DeleteAsync(uri);")]
    public void The_guard_detects_a_write_method_in_the_read_files(string source)
    {
        NamesAWriteMethod(source).ShouldBeTrue();
    }

    [Test]
    public void No_literal_in_the_read_files_names_recent_username_or_load_more()
    {
        var offenders = ReadFiles()
            .SelectMany(path => ForbiddenQueryLiterals(File.ReadAllText(path)).Select(literal => $"{RepositoryPaths.Relative(path)}: {literal}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("const string Key = \"recent\";", "recent")]
    [TestCase("const string Key = \"recent=true\";", "recent=true")]
    [TestCase("var q = \"&recent=true\";", "&recent=true")]
    [TestCase("var q = \"?username=owner\";", "?username=owner")]
    [TestCase("const string Key = \"username=\";", "username=")]
    [TestCase("const string Key = \"filter\";", "filter")]
    [TestCase("const string Key = \"filter=unread\";", "filter=unread")]
    [TestCase("const string Key = \"load_more_notifications\";", "load_more_notifications")]
    [TestCase("const string Key = \"load_more\";", "load_more")]
    public void The_guard_detects_a_forbidden_query_literal(string source, string expected)
    {
        ForbiddenQueryLiterals(source).ShouldBe([expected]);
    }

    [TestCase("const string Key = \"username\";")]
    [TestCase("const string Key = \"original_username\";")]
    [TestCase("const string Key = \"filter_by_types\";")]
    [TestCase("const string Key = \"silent\";")]
    public void The_guard_accepts_a_json_property_and_the_allowed_query_names(string source)
    {
        ForbiddenQueryLiterals(source).ShouldBeEmpty();
    }

    [Test]
    public void The_key_is_set_only_as_the_user_api_key_header_in_the_client()
    {
        var users = RepositoryPaths.ApiSourceFiles()
            .Where(path => NamesTheKeyHeader(File.ReadAllText(path)))
            .Select(path => Path.GetFileName(path))
            .ToList();
        var client = File.ReadAllText(PathOf(Discourse, Discourse.ClientFile));
        var constants = File.ReadAllText(PathOf(Discourse, Discourse.ConstantsFile));

        users.Except(KeyHeaderFiles).ShouldBeEmpty();
        HeaderAdditions(client).ShouldBe([KeyHeaderConstant]);
        constants.ShouldContain($"KeyHeader = \"{KeyHeaderValue}\"");
        ReadFiles().Where(path => UsesAnotherCredentialHeader(File.ReadAllText(path))).Select(RepositoryPaths.Relative).ShouldBeEmpty();
    }

    [TestCase("request.Headers.Add(\"User-Api-Key\", key);")]
    [TestCase("request.Headers.Add(DiscourseApiConstants.KeyHeader, key);")]
    [TestCase("client.DefaultRequestHeaders.Add(DiscourseApiConstants.KeyHeader, key);")]
    public void The_guard_detects_the_key_header_outside_the_client(string source)
    {
        NamesTheKeyHeader(source).ShouldBeTrue();
    }

    [TestCase("request.Headers.Add(DiscourseApiConstants.KeyHeader, key);\nrequest.Headers.Add(\"Api-Key\", key);", 2)]
    [TestCase("request.Headers.Add(DiscourseApiConstants.KeyHeader, key);", 1)]
    [TestCase("request.Headers.TryAddWithoutValidation(\"X-Other\", key);", 1)]
    public void The_guard_counts_the_headers_a_client_adds(string source, int expected)
    {
        HeaderAdditions(source).Count.ShouldBe(expected);
    }

    [TestCase("using Microsoft.AspNetCore.Authorization;")]
    [TestCase("[Microsoft.AspNetCore.Authorization.Authorize(Policy = name)]")]
    public void The_namespace_of_the_route_policies_is_no_credential_header(string source)
    {
        UsesAnotherCredentialHeader(source).ShouldBeFalse();
    }

    [TestCase("request.Headers.Authorization = new AuthenticationHeaderValue(\"Bearer\", key);")]
    [TestCase("client.DefaultRequestHeaders.Authorization = value;")]
    [TestCase("request.Headers.Add(\"Cookie\", value);")]
    [TestCase("request.Headers.Add(\"Authorization\", value);")]
    public void The_guard_detects_another_credential_header(string source)
    {
        UsesAnotherCredentialHeader(source).ShouldBeTrue();
    }

    [Test]
    public void No_log_call_formats_a_host_name_id_code_title_or_text()
    {
        var placeholders = ReadFiles()
            .SelectMany(path => LogViolations(File.ReadAllText(path), Discourse.ExtraLogPlaceholders).Select(violation => $"{RepositoryPaths.Relative(path)}: {violation}"))
            .ToList();
        var arguments = ReadFiles()
            .SelectMany(path => LogArgumentsNamingContent(File.ReadAllText(path)).Select(name => $"{RepositoryPaths.Relative(path)}: {name}"))
            .ToList();

        placeholders.ShouldBeEmpty();
        arguments.ShouldBeEmpty();
    }

    [TestCase("logger.LogWarning(\"call {Route} ended: {Kind}\", route, host);", "host")]
    [TestCase("logger.LogWarning(\"call {Route} ended: {Kind}\", route, account.Host);", "Host")]
    [TestCase("logger.LogWarning(\"read {Result}\", post.UserName);", "UserName")]
    [TestCase("logger.LogInformation(\"read {Result}\", title);", "title")]
    [TestCase("logger.LogInformation(\"read {Result}\", item.Title);", "Title")]
    [TestCase("logger.LogInformation(\"read {Result}\", raw);", "raw")]
    [TestCase("logger.LogInformation(\"read {Result}\", key);", "key")]
    [TestCase("logger.LogInformation(\"read {Result}\", postId);", "postId")]
    [TestCase("logger.LogInformation(\"read {Result}\", account.Name);", "Name")]
    public void The_guard_detects_a_log_argument_that_names_content(string source, string expected)
    {
        LogArgumentsNamingContent(source).ShouldBe([expected]);
    }

    [Test]
    public void The_guard_accepts_the_allowed_log_arguments()
    {
        LogArgumentsNamingContent("logger.LogWarning(\"call {Route} for {AccountId} ended: {Kind}\", route, accountId, reply.Kind);")
            .ShouldBeEmpty();
        LogArgumentsNamingContent("logger.LogWarning(\"call {Route} ended: {ExceptionType}\", route, exception.GetType().Name);")
            .ShouldBeEmpty();
    }

    private static IEnumerable<string> ReadFiles() => FilesOf(Discourse);

    private static bool PassesTheGuard(ReadOnlyHttpAllowList allowList, IReadOnlySet<string> keys, string url)
    {
        var guard = new ReadOnlyRequestGuardHandler(allowList, keys) { InnerHandler = new FakeDiscourseHttpHandler() };
        using var invoker = new HttpMessageInvoker(guard, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        try
        {
            invoker.SendAsync(request, CancellationToken.None).GetAwaiter().GetResult().Dispose();
            return true;
        }
        catch (ReadOnlyRequestRefusedException)
        {
            return false;
        }
    }

    private static IReadOnlyList<string> NonGetMethodsAllowed(ReadOnlyHttpAllowList allowList, string path) =>
        SendingMethods.Where(method => allowList.IsAllowed(new HttpMethod(method), path)).ToList();

    private static bool NamesAWriteMethod(string source) =>
        UsesNonGetMethod(source) || MethodAssignment().IsMatch(StripComments(source)) || WriteMethodWord().IsMatch(StripComments(source));

    private static IReadOnlyList<string> ForbiddenQueryLiterals(string source) =>
        StripComments(source).Split('\n')
            .SelectMany(line => StringLiteralText().Matches(line).Select(match => match.Groups["text"].Value))
            .Where(text => ForbiddenQuery().IsMatch(text))
            .ToList();

    private static bool NamesTheKeyHeader(string source) =>
        StripComments(source).Contains(KeyHeaderConstant, StringComparison.Ordinal)
            || StripComments(source).Contains($"\"{KeyHeaderValue}\"", StringComparison.Ordinal);

    private static IReadOnlyList<string> HeaderAdditions(string source) =>
        HeaderAdd().Matches(StripComments(source)).Select(match => match.Groups["name"].Value.Trim()).ToList();

    private static bool UsesAnotherCredentialHeader(string source) => CredentialHeader().IsMatch(StripComments(source));

    [GeneratedRegex(@"\.\s*Method\s*=(?!=)")]
    private static partial Regex MethodAssignment();

    [GeneratedRegex(@"\b(?:PostAsync|PutAsync|PatchAsync|DeleteAsync|PostAsJsonAsync|PutAsJsonAsync|PatchAsJsonAsync)\b")]
    private static partial Regex WriteMethodWord();

    [GeneratedRegex("\"(?<text>(?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex StringLiteralText();

    [GeneratedRegex(@"^(?:[?&]?recent(?:=.*)?|[?&]?username=.*|\?username|[?&]?filter(?:=.*)?|.*load_more.*)$")]
    private static partial Regex ForbiddenQuery();

    [GeneratedRegex(@"\.Headers\s*\.\s*(?:TryAddWithoutValidation|Add)\s*\(\s*(?<name>[^,)]+)")]
    private static partial Regex HeaderAdd();

    [GeneratedRegex(@"(?<!\bAspNetCore)\.Authorization\b|\bAuthenticationHeaderValue\b|\""(?:Cookie|Authorization|Set-Cookie)\""", RegexOptions.IgnoreCase)]
    private static partial Regex CredentialHeader();
}
