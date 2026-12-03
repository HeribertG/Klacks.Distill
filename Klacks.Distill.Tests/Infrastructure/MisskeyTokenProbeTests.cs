// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Misskey;
using Klacks.Distill.Api.Infrastructure.Network;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The one-request probe of a new Misskey token against the fake server behind the real guard: each answer maps to its result, the
/// body is exactly a one-item, never-mark-read request of the three addressed types, and the token is only in the bearer header.
/// The chat probe is one chat history request of one partner.
/// </summary>
[TestFixture]
public class MisskeyTokenProbeTests
{
    private const string Host = "misskey.example";
    private const string Token = "abcdefghij0123456789ABCDEFGHIJ01";
    private const string ListPath = "api/i/notifications";
    private const string ChatPath = "api/chat/history";

    private static readonly Guid AccountId = Guid.Parse("66666666-6666-6666-6666-666666666666");

    private FakeMisskeyHttpHandler _server = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _server = new FakeMisskeyHttpHandler();
        _logs = new LogCapture();
    }

    [TearDown]
    public void TearDown() => _server.Dispose();

    [Test]
    public async Task A_readable_list_is_ok_and_the_body_is_limit_one_and_mark_as_read_false()
    {
        _server.OnJson(ListPath, MisskeyTestJson.List());

        var answer = await CreateProbe().ProbeAsync(AccountId, Host, Token, CancellationToken.None);

        answer.Result.ShouldBe(MisskeyTokenProbeResult.Ok);
        answer.RetryAfterSeconds.ShouldBeNull();
        var request = _server.RequestsFor(ListPath).Single();
        request.HttpMethod.ShouldBe(HttpMethod.Post);
        request.AuthorizationScheme.ShouldBe("Bearer");
        request.AuthorizationParameter.ShouldBe(Token);
        request.Body.ShouldNotContain(Token);
        request.Query.ShouldBeEmpty();
        using var body = JsonDocument.Parse(request.Body);
        var properties = body.RootElement.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.GetRawText());
        properties.Keys.Order(StringComparer.Ordinal).ShouldBe(["includeTypes", "limit", "markAsRead"]);
        properties["limit"].ShouldBe("1");
        properties["markAsRead"].ShouldBe("false");
        properties["includeTypes"].ShouldBe("""["mention","reply","quote"]""");
    }

    [TestCase(HttpStatusCode.Unauthorized, MisskeyTokenProbeResult.Refused)]
    [TestCase(HttpStatusCode.Forbidden, MisskeyTokenProbeResult.MissingPermission)]
    [TestCase(HttpStatusCode.InternalServerError, MisskeyTokenProbeResult.Unavailable)]
    [TestCase(HttpStatusCode.BadRequest, MisskeyTokenProbeResult.Unavailable)]
    [TestCase(HttpStatusCode.Found, MisskeyTokenProbeResult.Unavailable)]
    public async Task Each_failure_maps_to_its_result(HttpStatusCode status, MisskeyTokenProbeResult expected)
    {
        _server.On(ListPath, _ => FakeHttpAnswer.WithStatus(status));

        var answer = await CreateProbe().ProbeAsync(AccountId, Host, Token, CancellationToken.None);

        answer.Result.ShouldBe(expected);
        answer.RetryAfterSeconds.ShouldBeNull();
    }

    [Test]
    public async Task A_rate_limit_carries_its_seconds()
    {
        _server.On(ListPath, _ => FakeHttpAnswer.WithStatus(
            HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "17" }));

        var answer = await CreateProbe().ProbeAsync(AccountId, Host, Token, CancellationToken.None);

        answer.Result.ShouldBe(MisskeyTokenProbeResult.RateLimited);
        answer.RetryAfterSeconds.ShouldBe(17);
    }

    [Test]
    public async Task An_unreadable_list_is_unavailable()
    {
        _server.OnJson(ListPath, "{}");

        (await CreateProbe().ProbeAsync(AccountId, Host, Token, CancellationToken.None)).Result.ShouldBe(MisskeyTokenProbeResult.Unavailable);
    }

    [Test]
    public async Task A_token_of_the_wrong_shape_is_refused_without_a_request()
    {
        (await CreateProbe().ProbeAsync(AccountId, Host, "0123456789abcdef", CancellationToken.None)).Result
            .ShouldBe(MisskeyTokenProbeResult.Refused);

        _server.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_chat_probe_reads_one_partner_and_is_true_only_for_a_readable_history()
    {
        _server.Enqueue(ChatPath, FakeHttpAnswer.Json(MisskeyTestJson.Chat()));
        _server.Enqueue(ChatPath, FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));
        _server.Enqueue(ChatPath, FakeHttpAnswer.WithStatus(HttpStatusCode.Forbidden));
        _server.Enqueue(ChatPath, FakeHttpAnswer.WithStatus(HttpStatusCode.NotFound));
        var probe = CreateProbe();

        (await probe.ChatProbeAsync(AccountId, Host, Token, CancellationToken.None)).ShouldBeTrue();
        (await probe.ChatProbeAsync(AccountId, Host, Token, CancellationToken.None)).ShouldBeFalse();
        (await probe.ChatProbeAsync(AccountId, Host, Token, CancellationToken.None)).ShouldBeFalse();
        (await probe.ChatProbeAsync(AccountId, Host, Token, CancellationToken.None)).ShouldBeFalse();

        var requests = _server.RequestsFor(ChatPath);
        requests.Count.ShouldBe(4);
        requests.ShouldAllBe(request => request.Body == """{"limit":1,"room":false}""" && request.AuthorizationParameter == Token);
    }

    [Test]
    public async Task The_log_shows_no_host_or_token()
    {
        _server.On(ListPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));

        await CreateProbe().ProbeAsync(AccountId, Host, Token, CancellationToken.None);

        var logged = string.Join("\n", _logs.AllText);
        _logs.Entries.ShouldNotBeEmpty();
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain(Token);
    }

    private MisskeyTokenProbe CreateProbe()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ =>
        {
            var guard = new ReadOnlyRequestGuardHandler(MisskeyApiPaths.AllowList, MisskeyApiPaths.NoQueryKeys) { InnerHandler = _server };
            var http = new HttpClient(guard, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, MisskeyApiConstants.ClientOptions);
            return http;
        });
        return new MisskeyTokenProbe(
            new MisskeyApiClient(factory, MisskeyApiConstants.ClientOptions, new CapturingLogger<MisskeyApiClient>(_logs)));
    }
}
