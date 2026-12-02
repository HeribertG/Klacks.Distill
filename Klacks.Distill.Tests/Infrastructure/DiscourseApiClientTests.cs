// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Discourse;
using Klacks.Distill.Api.Infrastructure.Network;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Runs the read client against the fake forum on a test host, behind the real read-only guard of its allow-list; nothing leaves the
/// process. Every failing call also checks that no key, host, id or text reaches the log.
/// </summary>
[TestFixture]
public class DiscourseApiClientTests
{
    private const string Host = "forum.example";
    private const string Key = "0123456789abcdef0123456789abcdef";
    private const string TextMarker = "post-text-marker-5d1e";
    private const string MePath = "session/current.json";
    private const string ListPath = "notifications.json";
    private const string PostId = "5001";
    private const string PostPath = "posts/5001.json";
    private const int RetryAfterSeconds = 23;

    private static readonly Guid AccountId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private FakeDiscourseHttpHandler _forum = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _forum = new FakeDiscourseHttpHandler();
        _logs = new LogCapture();
    }

    [TearDown]
    public void TearDown() => _forum.Dispose();

    [Test]
    public async Task Every_list_request_carries_exactly_filter_by_types_limit_offset_silent_true()
    {
        _forum.OnJson(ListPath, DiscourseTestJson.List());
        var client = CreateClient();

        for (var page = 0; page < 3; page++)
        {
            (await client.ListAsync(AccountId, Host, Key, page, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Ok);
        }

        _forum.Requests.Select(request => request.Query["offset"]).ShouldBe(["0", "60", "120"]);
        foreach (var request in _forum.Requests)
        {
            request.HttpMethod.ShouldBe(HttpMethod.Get);
            request.Path.ShouldBe(ListPath);
            request.Query.Keys.OrderBy(key => key, StringComparer.Ordinal).ShouldBe(["filter_by_types", "limit", "offset", "silent"]);
            request.Query["filter_by_types"].ShouldBe("mentioned,replied,quoted,private_message");
            request.Query["limit"].ShouldBe("60");
            request.Query["silent"].ShouldBe("true");
        }
    }

    [TestCase(-1)]
    [TestCase(3)]
    public async Task A_page_outside_the_three_is_failed_without_sending(int page)
    {
        (await CreateClient().ListAsync(AccountId, Host, Key, page, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);

        _forum.Requests.ShouldBeEmpty();
    }

    [TestCase("filter_by_types=mentioned%2Creplied%2Cquoted%2Cprivate_message&limit=60")]
    [TestCase("filter_by_types=mentioned%2Creplied%2Cquoted%2Cprivate_message&limit=60&silent=false")]
    [TestCase("filter_by_types=mentioned%2Creplied%2Cquoted%2Cprivate_message&limit=60&silent=")]
    [TestCase("limit=60&silent=true")]
    [TestCase("filter_by_types=mentioned%2Cliked&limit=60&silent=true")]
    public async Task A_list_request_without_silent_true_never_leaves_the_client(string query)
    {
        using var http = GuardedHttpClient();

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(
            () => http.GetAsync(new Uri($"https://{Host}/{ListPath}?{query}")));

        _forum.Requests.ShouldBeEmpty();
    }

    [TestCase("recent=true")]
    [TestCase("username=owner")]
    [TestCase("user_api_key=" + Key)]
    [TestCase("filter=read")]
    [TestCase("silent=true")]
    [TestCase("offset=30")]
    public async Task Recent_username_and_user_api_key_query_keys_are_refused(string extra)
    {
        using var http = GuardedHttpClient();
        const string allowed = "filter_by_types=mentioned%2Creplied%2Cquoted%2Cprivate_message&limit=60&silent=true";

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(
            () => http.GetAsync(new Uri($"https://{Host}/{ListPath}?{allowed}&{extra}")));
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(
            () => http.GetAsync(new Uri($"https://{Host}/{MePath}?{extra}")));

        _forum.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_key_is_sent_only_in_the_user_api_key_header_and_no_client_id_header_is_sent()
    {
        _forum.OnJson(MePath, DiscourseTestJson.Me(7, "owner"));
        _forum.OnJson(ListPath, DiscourseTestJson.List());
        _forum.OnJson(PostPath, DiscourseTestJson.Post(5001));
        var client = CreateClient();

        await client.MeAsync(AccountId, Host, Key, CancellationToken.None);
        await client.ListAsync(AccountId, Host, Key, 0, CancellationToken.None);
        await client.GetPostAsync(AccountId, Host, Key, PostId, CancellationToken.None);

        _forum.Requests.Select(request => request.Path).ShouldBe([MePath, ListPath, PostPath]);
        foreach (var request in _forum.Requests)
        {
            request.Uri.Scheme.ShouldBe(Uri.UriSchemeHttps);
            request.Uri.Host.ShouldBe(Host);
            request.Uri.ToString().ShouldNotContain(Key);
            request.Body.ShouldBeEmpty();
            request.AuthorizationScheme.ShouldBeNull();
            request.Headers["User-Api-Key"].ShouldBe(Key);
            request.Headers["User-Agent"].ShouldBe("Klacks.Distill");
            request.Headers.Keys.ShouldBe(["Accept", "User-Agent", "User-Api-Key"], ignoreOrder: true);
        }
    }

    [TestCase("")]
    [TestCase("0123456789ABCDEF0123456789ABCDEF")]
    [TestCase("0123456789abcdef0123456789abcde")]
    [TestCase("0123456789abcdef0123456789abcdef\r\nX: y")]
    public async Task A_key_of_the_wrong_shape_is_never_sent_and_needs_sign_in(string key)
    {
        var client = CreateClient();

        (await client.MeAsync(AccountId, Host, key, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.SignInRequired);
        (await client.ListAsync(AccountId, Host, key, 0, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.SignInRequired);
        (await client.GetPostAsync(AccountId, Host, key, PostId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.SignInRequired);

        _forum.Requests.ShouldBeEmpty();
    }

    [TestCase("Forum.Example")]
    [TestCase("forum.example/")]
    [TestCase("localhost")]
    [TestCase("10.0.0.1")]
    [TestCase("forum.example:8443")]
    public async Task A_host_that_is_not_normalised_is_failed_without_sending(string host)
    {
        var client = CreateClient();

        (await client.MeAsync(AccountId, host, Key, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ListAsync(AccountId, host, Key, 0, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);

        _forum.Requests.ShouldBeEmpty();
        LogShowsNoContent(host);
    }

    [TestCase("0")]
    [TestCase("01")]
    [TestCase("12a")]
    [TestCase("1234567890123456789")]
    [TestCase("1/../2")]
    public async Task A_post_id_of_the_wrong_shape_is_failed_without_sending(string postId)
    {
        (await CreateClient().GetPostAsync(AccountId, Host, Key, postId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);

        _forum.Requests.ShouldBeEmpty();
    }

    [TestCase(MePath)]
    [TestCase(ListPath)]
    public async Task A_403_invalid_access_on_list_or_me_is_sign_in_required(string path)
    {
        _forum.On(path, _ => new FakeHttpAnswer(HttpStatusCode.Forbidden, DiscourseTestJson.Forbidden("invalid_access")));
        var client = CreateClient();

        var kind = path == MePath
            ? (await client.MeAsync(AccountId, Host, Key, CancellationToken.None)).Kind
            : (await client.ListAsync(AccountId, Host, Key, 0, CancellationToken.None)).Kind;

        kind.ShouldBe(NetworkCallKind.SignInRequired);
        LogShowsNoContent();
    }

    [TestCase("not_logged_in")]
    [TestCase("Invalid Access")]
    [TestCase(null)]
    public async Task A_403_without_that_type_is_forbidden(string? errorType)
    {
        var body = errorType is null ? "<html>blocked</html>" : DiscourseTestJson.Forbidden(errorType);
        _forum.On(ListPath, _ => new FakeHttpAnswer(HttpStatusCode.Forbidden, body, errorType is null ? "text/html" : "application/json"));
        _forum.On(MePath, _ => new FakeHttpAnswer(HttpStatusCode.Forbidden, body, errorType is null ? "text/html" : "application/json"));
        var client = CreateClient();

        (await client.ListAsync(AccountId, Host, Key, 0, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Forbidden);
        (await client.MeAsync(AccountId, Host, Key, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Forbidden);
    }

    [Test]
    public async Task A_404_on_a_post_is_gone_a_403_invalid_access_is_sign_in_any_other_403_forbidden()
    {
        var client = CreateClient();
        _forum.Enqueue(PostPath, FakeHttpAnswer.WithStatus(HttpStatusCode.NotFound));
        _forum.Enqueue(PostPath, new FakeHttpAnswer(HttpStatusCode.Forbidden, DiscourseTestJson.Forbidden("invalid_access")));
        _forum.Enqueue(PostPath, new FakeHttpAnswer(HttpStatusCode.Forbidden, DiscourseTestJson.Forbidden("not_logged_in")));

        (await client.GetPostAsync(AccountId, Host, Key, PostId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Gone);
        (await client.GetPostAsync(AccountId, Host, Key, PostId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.SignInRequired);
        (await client.GetPostAsync(AccountId, Host, Key, PostId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Forbidden);
    }

    [Test]
    public async Task A_404_on_the_list_or_me_is_failed_not_gone()
    {
        var client = CreateClient();

        (await client.ListAsync(AccountId, Host, Key, 0, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.MeAsync(AccountId, Host, Key, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [Test]
    public async Task A_deleted_post_is_gone_and_a_post_with_another_id_is_failed()
    {
        var client = CreateClient();
        _forum.Enqueue(PostPath, FakeHttpAnswer.Json(DiscourseTestJson.Post(5001, deletedAt: "2026-12-01T11:00:00.000Z")));
        _forum.Enqueue(PostPath, FakeHttpAnswer.Json(DiscourseTestJson.Post(5002)));

        (await client.GetPostAsync(AccountId, Host, Key, PostId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Gone);
        (await client.GetPostAsync(AccountId, Host, Key, PostId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [Test]
    public async Task A_post_gives_its_author_and_raw_text_cut()
    {
        var long_ = TextMarker + new string('x', 25000);
        _forum.OnJson(PostPath, DiscourseTestJson.Post(5001, userName: "ali​ce", raw: long_));

        var result = await CreateClient().GetPostAsync(AccountId, Host, Key, PostId, CancellationToken.None);

        result.IsOk.ShouldBeTrue();
        result.Value.Id.ShouldBe(PostId);
        result.Value.UserName.ShouldBe("alice");
        result.Value.Raw.Length.ShouldBe(20000);
        result.Value.Raw.ShouldStartWith(TextMarker);
        result.Value.ToString().ShouldNotContain(TextMarker);
    }

    [Test]
    public async Task A_hidden_post_without_raw_has_an_empty_text()
    {
        _forum.OnJson(PostPath, DiscourseTestJson.Post(5001, raw: null));

        var result = await CreateClient().GetPostAsync(AccountId, Host, Key, PostId, CancellationToken.None);

        result.IsOk.ShouldBeTrue();
        result.Value.Raw.ShouldBeEmpty();
    }

    [Test]
    public async Task A_429_carries_retry_after()
    {
        var headers = new Dictionary<string, string> { ["Retry-After"] = "23" };
        _forum.On(ListPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.TooManyRequests, headers));

        var result = await CreateClient().ListAsync(AccountId, Host, Key, 0, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.RateLimited);
        result.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
    }

    [TestCase(HttpStatusCode.Found)]
    [TestCase(HttpStatusCode.MovedPermanently)]
    public async Task A_redirect_or_html_is_failed(HttpStatusCode status)
    {
        var headers = new Dictionary<string, string> { ["Location"] = "https://evil.example/" + ListPath };
        _forum.Enqueue(ListPath, FakeHttpAnswer.WithStatus(status, headers));
        _forum.Enqueue(ListPath, new FakeHttpAnswer(HttpStatusCode.OK, "<html>" + TextMarker + "</html>", "text/html"));
        var client = CreateClient();

        (await client.ListAsync(AccountId, Host, Key, 0, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ListAsync(AccountId, Host, Key, 0, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);

        _forum.Requests.Count.ShouldBe(2);
        _forum.Requests.ShouldAllBe(request => request.Uri.Host == Host);
        LogShowsNoContent();
    }

    [Test]
    public async Task The_load_more_url_is_never_requested()
    {
        _forum.OnJson(ListPath, DiscourseTestJson.List(DiscourseTestJson.NotificationNode(11)));

        var result = await CreateClient().ListAsync(AccountId, Host, Key, 0, CancellationToken.None);

        result.IsOk.ShouldBeTrue();
        _forum.Requests.Count.ShouldBe(1);
        _forum.Requests.Single().Query.ShouldNotContainKey("username");
        _forum.Requests.Single().Query.ShouldNotContainKey("recent");
    }

    [Test]
    public async Task A_list_answer_that_is_not_an_object_with_a_notification_array_is_failed()
    {
        _forum.Enqueue(ListPath, FakeHttpAnswer.Json("[]"));
        _forum.Enqueue(ListPath, FakeHttpAnswer.Json("{\"notifications\":{}}"));
        var client = CreateClient();

        (await client.ListAsync(AccountId, Host, Key, 0, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ListAsync(AccountId, Host, Key, 0, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [Test]
    public async Task The_me_answer_needs_a_positive_numeric_id_and_a_name()
    {
        var client = CreateClient();
        _forum.Enqueue(MePath, FakeHttpAnswer.Json(DiscourseTestJson.Me(7, "owner")));
        _forum.Enqueue(MePath, FakeHttpAnswer.Json(DiscourseTestJson.Me(0, "owner")));
        _forum.Enqueue(MePath, FakeHttpAnswer.Json(DiscourseTestJson.Me(-3, "owner")));
        _forum.Enqueue(MePath, FakeHttpAnswer.Json(DiscourseTestJson.Me(JsonValue.Create("7"), "owner")));
        _forum.Enqueue(MePath, FakeHttpAnswer.Json(DiscourseTestJson.Me(7, "  ")));
        _forum.Enqueue(MePath, FakeHttpAnswer.Json(DiscourseTestJson.Me(7, null)));
        _forum.Enqueue(MePath, FakeHttpAnswer.Json("{\"id\":7,\"username\":\"owner\"}"));

        var found = await client.MeAsync(AccountId, Host, Key, CancellationToken.None);
        found.IsOk.ShouldBeTrue();
        found.Value.UserId.ShouldBe("7");
        found.Value.UserName.ShouldBe("owner");
        for (var bad = 0; bad < 6; bad++)
        {
            (await client.MeAsync(AccountId, Host, Key, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        }
    }

    private void LogShowsNoContent(string? host = null)
    {
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain(Key);
        logged.ShouldNotContain(TextMarker);
        logged.ShouldNotContain(PostId);
        if (host is not null)
        {
            logged.ShouldNotContain(host);
        }
    }

    private HttpClient GuardedHttpClient()
    {
        var guard = new ReadOnlyRequestGuardHandler(DiscourseApiPaths.AllowList, DiscourseApiPaths.NoQueryKeys) { InnerHandler = _forum };
        var http = new HttpClient(guard, disposeHandler: false);
        NetworkHttpClientSetup.ApplyDefaultHeaders(http, DiscourseApiConstants.ClientOptions);
        return http;
    }

    private DiscourseApiClient CreateClient()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => GuardedHttpClient());
        return new DiscourseApiClient(factory, DiscourseApiConstants.ClientOptions, new CapturingLogger<DiscourseApiClient>(_logs));
    }
}
