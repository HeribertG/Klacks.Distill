// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using Klacks.Distill.Api.Infrastructure.HackerNews;
using Klacks.Distill.Api.Infrastructure.Network;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Runs the Hacker News client against the fake API; nothing leaves the process. Every call is a GET to the fixed host on one of the
/// two templates, without any identifying header; a JSON null is gone; every failure is a result and logs no name, id or text.
/// </summary>
[TestFixture]
public class HackerNewsApiClientTests
{
    private const string UserName = "owner";
    private const string TextMarker = "text-marker-5e1f";
    private const int TwoMegabytes = 2 * 1024 * 1024;

    private static readonly Guid AccountId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateTime Created = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    private FakeHackerNewsHttpHandler _api = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _api = new FakeHackerNewsHttpHandler();
        _logs = new LogCapture();
        _api.SetUser(UserName, HackerNewsTestJson.User(UserName, 8863, 8001));
        _api.SetItem("8863", HackerNewsTestJson.Story(8863, UserName, Created, "Title", 9001));
    }

    [TearDown]
    public void TearDown() => _api.Dispose();

    [Test]
    public async Task Each_call_is_a_get_to_the_fixed_host_with_the_json_suffix_and_no_body()
    {
        var client = CreateClient();

        var user = await client.GetUserAsync(AccountId, UserName, CancellationToken.None);
        var item = await client.GetItemAsync(AccountId, "8863", CancellationToken.None);

        user.Kind.ShouldBe(NetworkCallKind.Ok);
        user.Value!.Submitted.ShouldBe(["8863", "8001"]);
        item.Kind.ShouldBe(NetworkCallKind.Ok);
        item.Value!.Kids.ShouldBe(["9001"]);
        _api.Paths.ShouldBe(["v0/user/owner.json", "v0/item/8863.json"]);
        foreach (var request in _api.Requests)
        {
            request.HttpMethod.ShouldBe(HttpMethod.Get);
            request.Uri.Scheme.ShouldBe(Uri.UriSchemeHttps);
            request.Uri.Host.ShouldBe(FakeHackerNewsHttpHandler.ApiHost);
            request.Uri.IsDefaultPort.ShouldBeTrue();
            request.Uri.Query.ShouldBeEmpty();
            request.Body.ShouldBeEmpty();
        }
    }

    [Test]
    public async Task No_authorization_cookie_or_referer_header_is_sent_and_the_user_agent_is_fixed()
    {
        var client = CreateClient();

        await client.GetUserAsync(AccountId, UserName, CancellationToken.None);
        await client.GetItemAsync(AccountId, "8863", CancellationToken.None);

        foreach (var request in _api.Requests)
        {
            request.AuthorizationScheme.ShouldBeNull();
            request.Headers.Keys.ShouldBe(["User-Agent", "Accept"], ignoreOrder: true);
            request.Headers["User-Agent"].ShouldBe("Klacks.Distill");
            request.Headers["Accept"].ShouldBe(MediaTypeNames.Application.Json);
        }
    }

    [TestCase("pg/../x")]
    [TestCase("pg.json")]
    [TestCase("")]
    [TestCase("p g")]
    public async Task A_user_name_of_the_wrong_shape_is_failed_without_sending(string name)
    {
        var result = await CreateClient().GetUserAsync(AccountId, name, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed);
        _api.Requests.ShouldBeEmpty();
    }

    [TestCase("0")]
    [TestCase("abc")]
    [TestCase("1/../2")]
    [TestCase("1234567890123456789")]
    public async Task An_item_id_of_the_wrong_shape_is_failed_without_sending(string id)
    {
        var result = await CreateClient().GetItemAsync(AccountId, id, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed);
        _api.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_json_null_user_or_item_is_gone()
    {
        var client = CreateClient();

        (await client.GetUserAsync(AccountId, "nobody", CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Gone);
        (await client.GetItemAsync(AccountId, "999999999999", CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Gone);
    }

    [Test]
    public async Task A_user_whose_answered_id_differs_in_case_is_gone()
    {
        _api.SetUser("pg", HackerNewsTestJson.User("Pg", 1));

        (await CreateClient().GetUserAsync(AccountId, "pg", CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Gone);
    }

    [Test]
    public async Task An_item_whose_answered_id_differs_is_failed()
    {
        _api.SetItem("8864", HackerNewsTestJson.Story(8865, UserName, Created, "Title"));

        (await CreateClient().GetItemAsync(AccountId, "8864", CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.TooManyRequests)]
    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.MovedPermanently)]
    [TestCase(HttpStatusCode.NotFound)]
    public async Task A_403_429_500_redirect_or_non_json_is_unavailable_kind(HttpStatusCode status)
    {
        _api.Answer(FakeHackerNewsHttpHandler.ItemPath("8863"), FakeMastodonAnswer.WithStatus(status));

        var result = await CreateClient().GetItemAsync(AccountId, "8863", CancellationToken.None);

        result.Kind.ShouldNotBe(NetworkCallKind.Ok);
        result.Kind.ShouldNotBe(NetworkCallKind.Gone);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_non_json_answer_is_failed()
    {
        _api.Answer(
            FakeHackerNewsHttpHandler.UserPath(UserName),
            new FakeMastodonAnswer(HttpStatusCode.OK, "<html>" + TextMarker + "</html>", MediaTypeNames.Text.Html));

        (await CreateClient().GetUserAsync(AccountId, UserName, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        LogShowsNoSecret();
    }

    [Test]
    public async Task An_answer_over_two_megabytes_is_too_large()
    {
        _api.Answer(
            FakeHackerNewsHttpHandler.UserPath(UserName),
            FakeMastodonAnswer.Json("{\"id\":\"owner\",\"about\":\"" + new string('a', TwoMegabytes) + "\"}"));

        (await CreateClient().GetUserAsync(AccountId, UserName, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.TooLarge);
    }

    [Test]
    public async Task A_network_exception_is_failed_and_logs_only_the_exception_type()
    {
        _api.Fail(FakeHackerNewsHttpHandler.ItemPath("8863"), new HttpRequestException(TextMarker));

        var result = await CreateClient().GetItemAsync(AccountId, "8863", CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed);
        string.Join("\n", _logs.AllText).ShouldContain(nameof(HttpRequestException));
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_cancellation_by_the_caller_propagates()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(
            () => CreateClient().GetItemAsync(AccountId, "8863", cancellation.Token));
    }

    private HackerNewsApiClient CreateClient()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ =>
        {
            var client = new HttpClient(_api, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
            NetworkHttpClientSetup.ApplyDefaultHeaders(client, HackerNewsApiConstants.ClientOptions);
            return client;
        });
        return new HackerNewsApiClient(factory, HackerNewsApiConstants.ClientOptions, new CapturingLogger<HackerNewsApiClient>(_logs));
    }

    private void LogShowsNoSecret()
    {
        var logged = string.Join("\n", _logs.AllText);
        foreach (var secret in new[] { UserName, TextMarker, "8863", FakeHackerNewsHttpHandler.ApiHost })
        {
            logged.ShouldNotContain(secret);
        }
    }
}
