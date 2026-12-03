// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using System.Net.Mime;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Discourse;
using Klacks.Distill.Api.Infrastructure.HackerNews;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Network;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The second layer of the read-only rule on the named client: whoever builds a request through the client, a write, a path outside the
/// allow-list, a query key that is not allowed or a body is refused before the network handler sees it.
/// </summary>
[TestFixture]
public class ReadOnlyRequestGuardHandlerTests
{
    private const string Base = "https://social.example/";
    private const string ListPath = "api/v1/notifications";
    private const string AppPath = "api/v1/apps/verify_credentials";
    private const string Token = "mastodon-token-marker-0123456789abcdef";
    private const string OwnId = "1001";
    private const string RuledBase = "https://forum.example/";
    private const string RuledPath = "notifications.json";
    private const string RuledFilter = "mentioned,replied";
    private const string RuledQuery = RuledPath + "?filter_by_types=mentioned%2Creplied&limit=60&silent=true";

    private const string BodyBase = "https://misskey.example/";
    private const string NotificationsRoute = "api/i/notifications";
    private const string CheckRoute = "api/miauth/check";
    private const string AnyRoute = "api/any";
    private const string GetRoute = "api/get";
    private const string ValidBody = """{"limit":50,"markAsRead":false,"includeTypes":["mention","reply","quote"]}""";
    private const int SampleBodyLimit = 1024;

    private static readonly Guid AccountId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private FakeMastodonHttpHandler _network = null!;

    [SetUp]
    public void SetUp()
    {
        _network = new FakeMastodonHttpHandler();
        _network.OnJson(ListPath, "[]");
        _network.OnJson(AppPath, MastodonTestJson.App("read:notifications"));
    }

    [TearDown]
    public void TearDown() => _network.Dispose();

    [TestCase(ListPath)]
    [TestCase("api/v1/notifications?types%5B%5D=mention&limit=10&min_id=5&max_id=9")]
    [TestCase("api/v1/notifications/77")]
    [TestCase(AppPath)]
    public async Task A_get_on_an_allowed_path_with_allowed_query_keys_reaches_the_network(string relative)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        using var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, Base + relative), CancellationToken.None);

        _network.Requests.Count.ShouldBe(1);
    }

    [TestCase("POST")]
    [TestCase("PUT")]
    [TestCase("PATCH")]
    [TestCase("DELETE")]
    [TestCase("HEAD")]
    [TestCase("OPTIONS")]
    public async Task Any_method_but_get_is_refused_before_the_network(string method)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(new HttpMethod(method), Base + ListPath), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [TestCase("api/v1/statuses")]
    [TestCase("api/v1/notifications/clear")]
    [TestCase("api/v1/notifications/")]
    [TestCase("api/v1/notifications/abc")]
    [TestCase("api/v1/notifications//77")]
    [TestCase("oauth/revoke")]
    [TestCase("")]
    public async Task A_path_outside_the_allow_list_is_refused_before_the_network(string relative)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, Base + relative), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [TestCase("api/v1/notifications?access_token=abc")]
    [TestCase("api/v1/notifications?limit=10&exclude_types%5B%5D=mention")]
    [TestCase("api/v1/notifications?limit=10&limit=20")]
    [TestCase("api/v1/notifications?limit=10&")]
    [TestCase("api/v1/notifications?=x")]
    public async Task A_query_key_that_is_not_allowed_or_repeated_is_refused_before_the_network(string relative)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, Base + relative), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_get_with_a_body_is_refused_before_the_network()
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);
        using var request = new HttpRequestMessage(HttpMethod.Get, Base + ListPath) { Content = new StringContent("x") };

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () => await invoker.SendAsync(request, CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_second_user_of_the_named_client_cannot_post_or_reach_an_unlisted_path()
    {
        await using var provider = NamedClientProvider(MastodonApiPaths.AllowList);
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(MastodonApiConstants.HttpClientName);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await client.PostAsync(Base + ListPath, new StringContent("{}")));
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () => await client.DeleteAsync(Base + "api/v1/notifications/77"));
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () => await client.GetAsync(Base + "api/v1/statuses"));

        _network.Requests.ShouldBeEmpty();
        (await client.GetAsync(Base + ListPath)).Dispose();
        _network.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_refusal_by_the_named_client_is_a_failed_call_that_names_only_the_exception_type()
    {
        var logs = new LogCapture();
        var narrower = new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, ListPath)], new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal), _ => true);
        await using var provider = NamedClientProvider(narrower);
        var client = new MastodonApiClient(
            provider.GetRequiredService<IHttpClientFactory>(), MastodonApiConstants.ClientOptions, new CapturingLogger<MastodonApiClient>(logs));

        var result = await client.AppScopesAsync(AccountId, "social.example", Token, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed);
        _network.Requests.ShouldBeEmpty();
        var logged = string.Join("\n", logs.AllText);
        logged.ShouldContain(nameof(ReadOnlyRequestRefusedException));
        logged.ShouldNotContain(Token);
        logged.ShouldNotContain(OwnId);
    }

    [Test]
    public async Task A_request_to_another_host_is_refused_before_sending()
    {
        var pinned = new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, ListPath)],
            new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal),
            host => host == "social.example");
        using var invoker = Invoker(pinned);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://other.example/" + ListPath), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
        (await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, Base + ListPath), CancellationToken.None)).Dispose();
        _network.Requests.Count.ShouldBe(1);
    }

    [TestCase("https://social.example:8443/")]
    [TestCase("https://social.example:80/")]
    public async Task A_request_to_a_non_default_port_is_refused(string baseAddress)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, baseAddress + ListPath), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_request_with_user_info_in_the_address_is_refused()
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://user:secret@social.example/" + ListPath), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_request_with_a_host_header_is_refused()
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);
        using var request = new HttpRequestMessage(HttpMethod.Get, Base + ListPath);
        request.Headers.Host = "other.example";

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () => await invoker.SendAsync(request, CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_request_on_the_explicit_default_port_still_passes()
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        (await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://social.example:443/" + ListPath), CancellationToken.None)).Dispose();

        _network.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_plain_http_request_is_refused()
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "http://social.example/" + ListPath), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [TestCase("https://social.example/")]
    [TestCase("https://Social.Example/")]
    [TestCase("https://bücher.example/")]
    public async Task A_mastodon_request_to_a_normalised_host_still_passes(string baseAddress)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        (await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, baseAddress + ListPath), CancellationToken.None)).Dispose();

        _network.Requests.Count.ShouldBe(1);
    }

    [TestCase("https://localhost/")]
    [TestCase("https://10.0.0.5/")]
    [TestCase("https://social.local/")]
    public async Task A_mastodon_request_to_a_host_the_host_rule_refuses_is_refused(string baseAddress)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, baseAddress + ListPath), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [TestCase(RuledPath + "?filter_by_types=" + RuledFilter + "&limit=60")]
    [TestCase(RuledPath + "?limit=60&silent=true")]
    [TestCase(RuledPath)]
    public async Task A_route_query_rule_refuses_a_missing_required_key(string relative)
    {
        using var invoker = RuledInvoker();

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, RuledBase + relative), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [TestCase("silent=false")]
    [TestCase("silent=1")]
    [TestCase("silent=")]
    public async Task A_route_query_rule_refuses_a_wrong_value(string silent)
    {
        using var invoker = RuledInvoker();

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(
                new HttpRequestMessage(HttpMethod.Get, RuledBase + RuledPath + "?filter_by_types=" + RuledFilter + "&limit=60&" + silent),
                CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [TestCase("recent=true")]
    [TestCase("username=someone")]
    [TestCase("user_api_key=abc")]
    public async Task A_route_query_rule_refuses_an_unknown_key(string extra)
    {
        using var invoker = RuledInvoker();

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, RuledBase + RuledQuery + "&" + extra), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [TestCase("silent=true")]
    [TestCase("offset=0&offset=60")]
    public async Task A_route_query_rule_refuses_a_repeated_key(string extra)
    {
        using var invoker = RuledInvoker();

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, RuledBase + RuledQuery + "&" + extra), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_route_query_rule_refuses_a_double_question_mark()
    {
        using var invoker = RuledInvoker();

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, RuledBase + RuledPath + "??" + RuledQuery[(RuledPath.Length + 1)..]), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_query_key_list_refuses_a_double_question_mark()
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, Base + ListPath + "??limit=10"), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [TestCase(RuledPath + "?filter_by_types=" + RuledFilter + "&limit=60&silent")]
    [TestCase(RuledQuery + "&offset")]
    [TestCase(RuledQuery + "&")]
    public async Task A_route_query_rule_refuses_a_key_without_value(string relative)
    {
        using var invoker = RuledInvoker();

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, RuledBase + relative), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [TestCase(RuledQuery)]
    [TestCase(RuledQuery + "&offset=0")]
    [TestCase(RuledQuery + "&offset=120")]
    [TestCase(RuledPath + "?silent=true&offset=60&limit=60&filter_by_types=" + RuledFilter)]
    public async Task A_query_that_meets_the_route_rule_reaches_the_network(string relative)
    {
        using var invoker = RuledInvoker();

        (await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, RuledBase + relative), CancellationToken.None)).Dispose();

        _network.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_route_without_a_rule_keeps_the_client_wide_key_list()
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        (await invoker.SendAsync(
            new HttpRequestMessage(HttpMethod.Get, Base + ListPath + "?types%5B%5D=mention&limit=10"), CancellationToken.None)).Dispose();
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, Base + ListPath + "?silent=true"), CancellationToken.None));

        _network.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task An_escaped_value_is_checked_after_unescaping()
    {
        using var invoker = RuledInvoker();

        (await invoker.SendAsync(
            new HttpRequestMessage(HttpMethod.Get, RuledBase + RuledPath + "?filter_by_types=mentioned%2Creplied&limit=60&silent=%74rue"),
            CancellationToken.None)).Dispose();
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(
                new HttpRequestMessage(HttpMethod.Get, RuledBase + RuledPath + "?filter_by_types=mentioned%2Cliked&limit=60&silent=true"),
                CancellationToken.None));

        _network.Requests.Count.ShouldBe(1);
    }

    [TestCase(ValidBody)]
    [TestCase("""{"limit":1,"markAsRead":false,"includeTypes":["mention","reply","quote"]}""")]
    [TestCase("""{"includeTypes":["mention","reply","quote"],"markAsRead":false,"limit":50,"sinceId":"9xk2l1m3n0"}""")]
    [TestCase("""{"limit":50,"markAsRead":false,"includeTypes":["mention","reply","quote"],"sinceId":"9xk2l1m3n0","untilId":"9xk2l1m3n9"}""")]
    [TestCase("""{ "limit" : 50, "markAsRead" : false, "includeTypes" : [ "mention", "reply", "quote" ] }""")]
    public async Task A_body_with_mark_as_read_false_passes(string json)
    {
        using var invoker = BodyInvoker();

        await PassesAsync(invoker, Post(NotificationsRoute, json));

        _network.Requests.Single().Body.ShouldBe(json);
    }

    [TestCase("""{"limit":50,"includeTypes":["mention","reply","quote"]}""")]
    [TestCase("""{"markAsRead":false,"includeTypes":["mention","reply","quote"]}""")]
    [TestCase("""{"limit":50,"markAsRead":false}""")]
    [TestCase("{}")]
    public async Task A_body_without_mark_as_read_is_refused(string json)
    {
        using var invoker = BodyInvoker();

        await RefusedAsync(invoker, Post(NotificationsRoute, json));
    }

    [TestCase("true")]
    [TestCase("\"false\"")]
    [TestCase("0")]
    [TestCase("null")]
    [TestCase("[]")]
    [TestCase("{}")]
    public async Task Mark_as_read_true_string_false_number_zero_or_null_is_refused(string value)
    {
        using var invoker = BodyInvoker();

        await RefusedAsync(
            invoker, Post(NotificationsRoute, "{\"limit\":50,\"markAsRead\":" + value + ",\"includeTypes\":[\"mention\",\"reply\",\"quote\"]}"));
    }

    [TestCase("""{"markAsRead":false,"limit":50,"includeTypes":["mention","reply","quote"],"markAsRead":true}""")]
    [TestCase("""{"markAsRead":true,"limit":50,"includeTypes":["mention","reply","quote"],"markAsRead":false}""")]
    [TestCase("""{"markAsRead":false,"limit":50,"includeTypes":["mention","reply","quote"],"markAsRead":false}""")]
    [TestCase("""{"markAsRead":false,"limit":50,"limit":1,"includeTypes":["mention","reply","quote"]}""")]
    public async Task A_duplicate_mark_as_read_is_refused(string json)
    {
        using var invoker = BodyInvoker();

        await RefusedAsync(invoker, Post(NotificationsRoute, json));
    }

    [TestCase("{\"limit\":50,\"markAsRead\":false,\"includeTypes\":[\"mention\",\"reply\",\"quote\"],\"mark\\u0041sRead\":true}")]
    [TestCase("{\"limit\":50,\"mark\\u0041sRead\":false,\"includeTypes\":[\"mention\",\"reply\",\"quote\"],\"mark\\u0041sRead\":true}")]
    [TestCase("{\"limit\":50,\"mark\\u0041sRead\":true,\"includeTypes\":[\"mention\",\"reply\",\"quote\"],\"markAsRead\":false}")]
    public async Task An_escaped_duplicate_name_is_refused(string json)
    {
        json.ShouldContain("\\u0041");
        using var invoker = BodyInvoker();

        await RefusedAsync(invoker, Post(NotificationsRoute, json));
    }

    [TestCase("\"i\":\"abcdefghijklmnopqrstuvwxyz012345\"")]
    [TestCase("\"excludeTypes\":[]")]
    [TestCase("\"untilDate\":1764000000000")]
    [TestCase("\"MarkAsRead\":false")]
    public async Task An_unknown_key_is_refused(string extra)
    {
        using var invoker = BodyInvoker();

        await RefusedAsync(invoker, Post(NotificationsRoute, ValidBody[..^1] + "," + extra + "}"));
    }

    [TestCase("[]")]
    [TestCase("""["limit",50]""")]
    [TestCase("\"markAsRead\"")]
    [TestCase("null")]
    [TestCase("false")]
    [TestCase("50")]
    public async Task A_non_object_body_is_refused(string json)
    {
        using var invoker = BodyInvoker();

        await RefusedAsync(invoker, Post(NotificationsRoute, json));
    }

    [TestCase("""{/*c*/"limit":50,"markAsRead":false,"includeTypes":["mention","reply","quote"]}""")]
    [TestCase("""{"limit":50,"markAsRead":false,"includeTypes":["mention","reply","quote"],}""")]
    [TestCase("""{"limit":50,"markAsRead":false,"includeTypes":["mention","reply","quote",]}""")]
    [TestCase("""{"limit":50,"markAsRead":false,"includeTypes":["mention","reply","quote"]} {}""")]
    [TestCase("""{"limit":50,"markAsRead":false,"includeTypes":["mention","reply","quote"]""")]
    [TestCase("""{"any":[[[[1]]]]}""")]
    public async Task Comments_trailing_commas_and_depth_over_four_are_refused(string json)
    {
        using var invoker = BodyInvoker();
        var route = json.StartsWith("{\"any\"", StringComparison.Ordinal) ? AnyRoute : NotificationsRoute;

        await RefusedAsync(invoker, Post(route, json));
    }

    [Test]
    public async Task A_body_of_depth_four_passes()
    {
        using var invoker = BodyInvoker();

        await PassesAsync(invoker, Post(AnyRoute, """{"any":[[[1]]]}"""));
    }

    [Test]
    public async Task A_body_at_the_limit_passes_and_one_byte_more_is_refused()
    {
        using var invoker = BodyInvoker();
        var atLimit = "{" + new string(' ', SampleBodyLimit - ValidBody.Length) + ValidBody[1..];
        var overLimit = "{" + new string(' ', SampleBodyLimit - ValidBody.Length + 1) + ValidBody[1..];
        Encoding.UTF8.GetByteCount(atLimit).ShouldBe(SampleBodyLimit);

        await RefusedAsync(invoker, Post(NotificationsRoute, overLimit));
        await PassesAsync(invoker, Post(NotificationsRoute, atLimit));
    }

    [Test]
    public async Task A_body_over_the_limit_or_without_length_is_refused()
    {
        using var invoker = BodyInvoker();
        var stream = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ValidBody)));
        stream.Headers.ContentType = MediaTypeHeaderValue.Parse(MediaTypeNames.Application.Json);
        stream.Headers.ContentLength = Encoding.UTF8.GetByteCount(ValidBody);
        var chunked = Post(NotificationsRoute, ValidBody);
        chunked.Headers.TransferEncodingChunked = true;
        var memory = new ReadOnlyMemoryContent(Encoding.UTF8.GetBytes(ValidBody));
        memory.Headers.ContentType = MediaTypeHeaderValue.Parse(MediaTypeNames.Application.Json);

        await RefusedAsync(invoker, new HttpRequestMessage(HttpMethod.Post, BodyBase + NotificationsRoute) { Content = stream });
        await RefusedAsync(invoker, chunked);
        await RefusedAsync(invoker, new HttpRequestMessage(HttpMethod.Post, BodyBase + NotificationsRoute) { Content = memory });
        await RefusedAsync(invoker, Post(NotificationsRoute, "{" + new string(' ', SampleBodyLimit) + ValidBody[1..]));
    }

    [TestCase("text/plain")]
    [TestCase("application/json; charset=utf-16")]
    [TestCase("application/json; charset=iso-8859-1")]
    [TestCase("application/json; foo=bar")]
    [TestCase("application/x-www-form-urlencoded")]
    [TestCase("text/json")]
    [TestCase(null)]
    public async Task A_wrong_content_type_charset_or_an_encoding_is_refused(string? contentType)
    {
        using var invoker = BodyInvoker();
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes(ValidBody));
        content.Headers.ContentType = contentType is null ? null : MediaTypeHeaderValue.Parse(contentType);

        await RefusedAsync(invoker, new HttpRequestMessage(HttpMethod.Post, BodyBase + NotificationsRoute) { Content = content });
    }

    [Test]
    public async Task A_content_encoding_is_refused()
    {
        using var invoker = BodyInvoker();
        var request = Post(NotificationsRoute, ValidBody);
        request.Content!.Headers.ContentEncoding.Add("gzip");

        await RefusedAsync(invoker, request);
    }

    [TestCase("application/json")]
    [TestCase("application/json; charset=utf-8")]
    [TestCase("application/json; charset=UTF-8")]
    public async Task A_json_content_type_with_or_without_utf8_charset_passes(string contentType)
    {
        using var invoker = BodyInvoker();
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes(ValidBody));
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);

        await PassesAsync(invoker, new HttpRequestMessage(HttpMethod.Post, BodyBase + NotificationsRoute) { Content = content });
    }

    [TestCase(1)]
    [TestCase(-1)]
    public async Task A_declared_length_that_differs_from_the_bytes_is_refused(int difference)
    {
        using var invoker = BodyInvoker();
        var request = Post(NotificationsRoute, ValidBody);
        request.Content!.Headers.ContentLength = Encoding.UTF8.GetByteCount(ValidBody) + difference;

        await RefusedAsync(invoker, request);
    }

    [Test]
    public async Task A_body_with_a_byte_order_mark_is_refused()
    {
        using var invoker = BodyInvoker();
        var content = new ByteArrayContent([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(ValidBody)]);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(MediaTypeNames.Application.Json);

        await RefusedAsync(invoker, new HttpRequestMessage(HttpMethod.Post, BodyBase + NotificationsRoute) { Content = content });
    }

    [Test]
    public async Task A_body_with_invalid_utf8_is_refused()
    {
        using var invoker = BodyInvoker();
        byte[] invalidName = [.. Encoding.UTF8.GetBytes(ValidBody[..^1] + ",\""), 0xFF, .. Encoding.UTF8.GetBytes("\":1}")];
        byte[] invalidValue = [.. Encoding.UTF8.GetBytes(ValidBody[..^1] + ",\"sinceId\":\"9xk2l1m3n"), 0xC0, .. Encoding.UTF8.GetBytes("\"}")];

        foreach (var bytes in new[] { invalidName, invalidValue })
        {
            var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = MediaTypeHeaderValue.Parse(MediaTypeNames.Application.Json);
            await RefusedAsync(invoker, new HttpRequestMessage(HttpMethod.Post, BodyBase + NotificationsRoute) { Content = content });
        }
    }

    [TestCase("1e0")]
    [TestCase("5e1")]
    [TestCase("50.0")]
    [TestCase("-0")]
    [TestCase("-50")]
    [TestCase("\"50\"")]
    [TestCase("51")]
    [TestCase("2147483698")]
    public async Task A_limit_that_is_not_a_plain_allowed_integer_is_refused(string limit)
    {
        using var invoker = BodyInvoker();

        await RefusedAsync(
            invoker, Post(NotificationsRoute, "{\"limit\":" + limit + ",\"markAsRead\":false,\"includeTypes\":[\"mention\",\"reply\",\"quote\"]}"));
    }

    [TestCase("""["mention","reply"]""")]
    [TestCase("""["reply","mention","quote"]""")]
    [TestCase("""["mention","reply","quote","follow"]""")]
    [TestCase("""["mention","reply",["quote"]]""")]
    [TestCase("\"mention\"")]
    public async Task Include_types_other_than_exactly_the_addressed_list_are_refused(string types)
    {
        using var invoker = BodyInvoker();

        await RefusedAsync(invoker, Post(NotificationsRoute, "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":" + types + "}"));
    }

    [TestCase(NotificationsRoute + "?limit=50", ValidBody)]
    [TestCase(NotificationsRoute + "?sinceId=9xk2l1m3n0", ValidBody)]
    [TestCase(CheckRoute + "?x=1", null)]
    public async Task A_post_with_a_query_is_refused(string relative, string? json)
    {
        using var invoker = BodyInvoker();
        var request = new HttpRequestMessage(HttpMethod.Post, BodyBase + relative)
        {
            Content = json is null ? null : new StringContent(json, Encoding.UTF8, MediaTypeNames.Application.Json),
        };

        await RefusedAsync(invoker, request);
    }

    [Test]
    public async Task An_empty_rule_route_refuses_any_content_and_passes_none()
    {
        using var invoker = BodyInvoker();

        await RefusedAsync(invoker, Post(CheckRoute, "{}"));
        await RefusedAsync(invoker, Post(CheckRoute, string.Empty));
        await RefusedAsync(invoker, new HttpRequestMessage(HttpMethod.Post, BodyBase + CheckRoute) { Content = new ByteArrayContent([]) });
        await PassesAsync(invoker, new HttpRequestMessage(HttpMethod.Post, BodyBase + CheckRoute));
    }

    [Test]
    public async Task A_get_route_still_refuses_any_body()
    {
        using var invoker = BodyInvoker();

        await RefusedAsync(invoker, new HttpRequestMessage(HttpMethod.Get, BodyBase + GetRoute) { Content = Json(ValidBody) });
        await RefusedAsync(invoker, new HttpRequestMessage(HttpMethod.Get, BodyBase + NotificationsRoute));
        await RefusedAsync(invoker, Post(GetRoute, ValidBody));
        await RefusedAsync(invoker, new HttpRequestMessage(HttpMethod.Put, BodyBase + NotificationsRoute) { Content = Json(ValidBody) });
        await PassesAsync(invoker, new HttpRequestMessage(HttpMethod.Get, BodyBase + GetRoute));
    }

    [Test]
    public async Task The_bytes_sent_are_the_bytes_checked()
    {
        using var invoker = BodyInvoker();
        var checkedBody = Encoding.UTF8.GetBytes(ValidBody);
        var swapped = Encoding.UTF8.GetBytes(ValidBody.Replace("false", "true ", StringComparison.Ordinal));
        var content = new ShiftingByteArrayContent(checkedBody, swapped);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(MediaTypeNames.Application.Json);

        await PassesAsync(invoker, new HttpRequestMessage(HttpMethod.Post, BodyBase + NotificationsRoute) { Content = content });

        _network.Requests.Single().Body.ShouldBe(ValidBody);
    }

    [Test]
    public void A_synchronous_send_is_refused()
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);
        using var bodyInvoker = BodyInvoker();

        Should.Throw<ReadOnlyRequestRefusedException>(() =>
            invoker.Send(new HttpRequestMessage(HttpMethod.Get, Base + ListPath), CancellationToken.None));
        Should.Throw<ReadOnlyRequestRefusedException>(() =>
            bodyInvoker.Send(Post(NotificationsRoute, ValidBody), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public void The_handler_never_logs()
    {
        var type = typeof(ReadOnlyRequestGuardHandler);
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        type.GetConstructors().SelectMany(constructor => constructor.GetParameters()).Select(parameter => parameter.ParameterType)
            .Concat(type.GetFields(Members).Select(field => field.FieldType))
            .Concat(type.GetProperties(Members).Select(property => property.PropertyType))
            .ShouldNotContain(member => typeof(ILogger).IsAssignableFrom(member) || member.Name.Contains("Logger", StringComparison.Ordinal));
        typeof(RequestBodyRule).Assembly.GetType("Klacks.Distill.Api.Infrastructure.Network.RequestBodyCheck")!
            .GetFields(Members).ShouldNotContain(field => typeof(ILogger).IsAssignableFrom(field.FieldType));
    }

    [Test]
    public async Task Mastodon_hacker_news_and_discourse_requests_pass_unchanged()
    {
        _network.OnJson("v0/item/8863.json", "{}");
        _network.OnJson(DiscourseApiPaths.Notifications, "{}");
        using var mastodon = Invoker(MastodonApiPaths.AllowList);
        using var hackerNews = new HttpMessageInvoker(
            new ReadOnlyRequestGuardHandler(HackerNewsApiPaths.AllowList, HackerNewsApiPaths.QueryKeys) { InnerHandler = _network },
            disposeHandler: false);
        using var discourse = new HttpMessageInvoker(
            new ReadOnlyRequestGuardHandler(DiscourseApiPaths.AllowList, DiscourseApiPaths.NoQueryKeys) { InnerHandler = _network },
            disposeHandler: false);
        var hackerNewsBase = "https://" + HackerNewsApiConstants.Host + "/";
        var discourseQuery = DiscourseApiPaths.Notifications + "?filter_by_types=" + Uri.EscapeDataString(DiscourseNotificationTypes.FilterValue)
            + "&limit=" + DiscourseApiPaths.PageSizeText + "&silent=true";

        (await mastodon.SendAsync(new HttpRequestMessage(HttpMethod.Get, Base + ListPath + "?limit=10"), CancellationToken.None)).Dispose();
        (await hackerNews.SendAsync(new HttpRequestMessage(HttpMethod.Get, hackerNewsBase + "v0/item/8863.json"), CancellationToken.None)).Dispose();
        (await discourse.SendAsync(new HttpRequestMessage(HttpMethod.Get, RuledBase + discourseQuery), CancellationToken.None)).Dispose();
        _network.Requests.Count.ShouldBe(3);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await mastodon.SendAsync(new HttpRequestMessage(HttpMethod.Post, Base + ListPath) { Content = Json("{}") }, CancellationToken.None));
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await mastodon.SendAsync(new HttpRequestMessage(HttpMethod.Post, Base + ListPath), CancellationToken.None));
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await hackerNews.SendAsync(
                new HttpRequestMessage(HttpMethod.Post, hackerNewsBase + "v0/item/8863.json") { Content = Json("{}") }, CancellationToken.None));
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await discourse.SendAsync(
                new HttpRequestMessage(HttpMethod.Post, RuledBase + discourseQuery) { Content = Json("{}") }, CancellationToken.None));
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await discourse.SendAsync(
                new HttpRequestMessage(HttpMethod.Get, RuledBase + discourseQuery) { Content = Json("{}") }, CancellationToken.None));
        _network.Requests.Count.ShouldBe(3);
    }

    private static StringContent Json(string json) => new(json, Encoding.UTF8, MediaTypeNames.Application.Json);

    private static HttpRequestMessage Post(string relative, string json) =>
        new(HttpMethod.Post, BodyBase + relative) { Content = Json(json) };

    private async Task PassesAsync(HttpMessageInvoker invoker, HttpRequestMessage request)
    {
        var before = _network.Requests.Count;
        using (request)
        {
            (await invoker.SendAsync(request, CancellationToken.None)).Dispose();
        }

        _network.Requests.Count.ShouldBe(before + 1);
    }

    private async Task RefusedAsync(HttpMessageInvoker invoker, HttpRequestMessage request)
    {
        var before = _network.Requests.Count;
        using (request)
        {
            await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () => await invoker.SendAsync(request, CancellationToken.None));
        }

        _network.Requests.Count.ShouldBe(before);
    }

    private HttpMessageInvoker BodyInvoker()
    {
        _network.OnJson(NotificationsRoute, "[]");
        _network.OnJson(CheckRoute, "{}");
        _network.OnJson(AnyRoute, "{}");
        _network.OnJson(GetRoute, "{}");
        var notifications = new RequestBodyRule(
            new Dictionary<string, Func<JsonElement, bool>>(StringComparer.Ordinal)
            {
                ["limit"] = JsonValueRules.IsIntegerIn(1, 50),
                ["markAsRead"] = JsonValueRules.IsFalse,
                ["includeTypes"] = JsonValueRules.IsExactStringArray("mention", "reply", "quote"),
                ["sinceId"] = JsonValueRules.IsStringMatching(IsSampleId),
                ["untilId"] = JsonValueRules.IsStringMatching(IsSampleId),
            },
            new HashSet<string>(StringComparer.Ordinal) { "limit", "markAsRead", "includeTypes" });
        var any = new RequestBodyRule(
            new Dictionary<string, Func<JsonElement, bool>>(StringComparer.Ordinal) { ["any"] = _ => true },
            new HashSet<string>(StringComparer.Ordinal) { "any" });
        var allowList = new ReadOnlyHttpAllowList(
            [
                new AllowedRoute(HttpMethod.Post, NotificationsRoute, Body: notifications),
                new AllowedRoute(HttpMethod.Post, CheckRoute, Body: RequestBodyRule.Empty),
                new AllowedRoute(HttpMethod.Post, AnyRoute, Body: any),
                new AllowedRoute(HttpMethod.Get, GetRoute),
            ],
            new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal),
            _ => true,
            SampleBodyLimit);
        return new(
            new ReadOnlyRequestGuardHandler(allowList, new HashSet<string>(StringComparer.Ordinal)) { InnerHandler = _network },
            disposeHandler: false);
    }

    private static bool IsSampleId(string value) =>
        value.Length is >= 10 and <= 26 && value.All(char.IsAsciiLetterOrDigit);

    private HttpMessageInvoker RuledInvoker()
    {
        var rule = new QueryRule(
            new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal)
            {
                ["filter_by_types"] = value => value == RuledFilter,
                ["limit"] = value => value == "60",
                ["silent"] = value => value == "true",
                ["offset"] = value => value is "0" or "60" or "120",
            },
            new HashSet<string>(StringComparer.Ordinal) { "filter_by_types", "limit", "silent" });
        var allowList = new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, RuledPath, rule)], new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal), _ => true);
        return new(
            new ReadOnlyRequestGuardHandler(allowList, new HashSet<string>(StringComparer.Ordinal)) { InnerHandler = _network },
            disposeHandler: false);
    }

    private HttpMessageInvoker Invoker(ReadOnlyHttpAllowList allowList) =>
        new(new ReadOnlyRequestGuardHandler(allowList, MastodonApiPaths.QueryKeys) { InnerHandler = _network }, disposeHandler: false);

    private ServiceProvider NamedClientProvider(ReadOnlyHttpAllowList allowList)
    {
        var services = new ServiceCollection();
        services.AddNetworkHttpClient(
            MastodonApiConstants.HttpClientName, MastodonApiConstants.ClientOptions, allowList, MastodonApiPaths.QueryKeys);
        services.AddHttpClient(MastodonApiConstants.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _network);
        return services.BuildServiceProvider();
    }
}
