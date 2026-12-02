// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;
using Klacks.Distill.Api.Infrastructure.Network;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The Discourse authorisation client against the scripted forum, behind its real guard: the probe (D7), the device request (exactly
/// six fields, scope read, padding oaep, every code checked) and the poll. Nothing leaves the process; no request carries a key.
/// </summary>
[TestFixture]
public class DiscourseAuthorisationClientTests
{
    private const string Host = FakeDiscourseAuthorisationHandler.Host;
    private const string ClientId = "fedcba9876543210fedcba9876543210";
    private const string Nonce = "00112233445566778899aabbccddeeff";
    private const string PublicKey = "-----BEGIN PUBLIC KEY-----\nAAAA\n-----END PUBLIC KEY-----";

    private FakeDiscourseAuthorisationHandler _forum = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _forum = new FakeDiscourseAuthorisationHandler();
        _logs = new LogCapture();
    }

    [TearDown]
    public void TearDown() => _forum.Dispose();

    [Test]
    public async Task A_forum_with_the_device_flow_is_ok_with_its_title()
    {
        var probe = await CreateClient().ProbeAsync(Host, CancellationToken.None);

        probe.Kind.ShouldBe(DiscourseProbeKind.Ok);
        probe.Title.ShouldBe("Forum Title");
        _forum.Http.Requests.Select(request => (request.HttpMethod, request.Path)).ShouldBe(
            [(HttpMethod.Get, "site/basic-info.json"), (HttpMethod.Head, "user-api-key/new")]);
    }

    [TestCase("no-title", DiscourseProbeKind.NotDiscourse)]
    [TestCase("title-not-string", DiscourseProbeKind.NotDiscourse)]
    [TestCase("login-required-missing", DiscourseProbeKind.NotDiscourse)]
    [TestCase("info-array", DiscourseProbeKind.NotDiscourse)]
    [TestCase("info-404", DiscourseProbeKind.NotDiscourse)]
    [TestCase("info-redirect", DiscourseProbeKind.Unavailable)]
    [TestCase("info-html", DiscourseProbeKind.Unavailable)]
    [TestCase("info-500", DiscourseProbeKind.Unavailable)]
    [TestCase("info-429", DiscourseProbeKind.RateLimited)]
    [TestCase("version-3", DiscourseProbeKind.NoDeviceCode)]
    [TestCase("version-text", DiscourseProbeKind.NoDeviceCode)]
    [TestCase("device-code-false", DiscourseProbeKind.NoDeviceCode)]
    [TestCase("device-code-missing", DiscourseProbeKind.NoDeviceCode)]
    [TestCase("head-404", DiscourseProbeKind.NoDeviceCode)]
    [TestCase("head-redirect", DiscourseProbeKind.Unavailable)]
    [TestCase("head-500", DiscourseProbeKind.Unavailable)]
    [TestCase("head-429", DiscourseProbeKind.RateLimited)]
    public async Task The_probe_needs_basic_info_and_both_headers(string scenario, DiscourseProbeKind expected)
    {
        var redirect = new Dictionary<string, string> { ["Location"] = "https://evil.example/" };
        switch (scenario)
        {
            case "no-title": _forum.InfoJson = "{\"login_required\":false}"; break;
            case "title-not-string": _forum.InfoJson = "{\"title\":5,\"login_required\":false}"; break;
            case "login-required-missing": _forum.InfoJson = "{\"title\":\"Forum\"}"; break;
            case "info-array": _forum.InfoJson = "[]"; break;
            case "info-404": _forum.Http.On("site/basic-info.json", _ => FakeHttpAnswer.WithStatus(HttpStatusCode.NotFound)); break;
            case "info-redirect": _forum.Http.On("site/basic-info.json", _ => FakeHttpAnswer.WithStatus(HttpStatusCode.Found, redirect)); break;
            case "info-html": _forum.Http.On("site/basic-info.json", _ => new FakeHttpAnswer(HttpStatusCode.OK, "<html></html>", "text/html")); break;
            case "info-500": _forum.Http.On("site/basic-info.json", _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError)); break;
            case "info-429": _forum.Http.On("site/basic-info.json", _ => FakeHttpAnswer.WithStatus(HttpStatusCode.TooManyRequests)); break;
            case "version-3": _forum.ProbeHeaders["auth-api-version"] = "3"; break;
            case "version-text": _forum.ProbeHeaders["auth-api-version"] = "four"; break;
            case "device-code-false": _forum.ProbeHeaders["auth-api-device-code"] = "false"; break;
            case "device-code-missing": _forum.ProbeHeaders.Remove("auth-api-device-code"); break;
            case "head-404": _forum.Http.On("user-api-key/new", _ => FakeHttpAnswer.WithStatus(HttpStatusCode.NotFound)); break;
            case "head-redirect": _forum.Http.On("user-api-key/new", _ => FakeHttpAnswer.WithStatus(HttpStatusCode.Found, redirect)); break;
            case "head-500": _forum.Http.On("user-api-key/new", _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError)); break;
            case "head-429": _forum.Http.On("user-api-key/new", _ => FakeHttpAnswer.WithStatus(HttpStatusCode.TooManyRequests)); break;
        }

        var probe = await CreateClient().ProbeAsync(Host, CancellationToken.None);

        probe.Kind.ShouldBe(expected);
        if (expected != DiscourseProbeKind.Ok)
        {
            probe.Title.ShouldBeNull();
        }

        _forum.Http.Requests.ShouldAllBe(request => request.Uri.Host == Host);
        string.Join("\n", _logs.AllText).ShouldNotContain(Host);
    }

    [Test]
    public async Task The_probe_title_is_cleaned_and_capped()
    {
        _forum.InfoJson = new JsonObject { ["title"] = "  My​ Fo\nrum " + new string('x', 200), ["login_required"] = true }.ToJsonString();

        var probe = await CreateClient().ProbeAsync(Host, CancellationToken.None);

        probe.Kind.ShouldBe(DiscourseProbeKind.Ok);
        probe.Title!.Length.ShouldBeLessThanOrEqualTo(80);
        probe.Title.ShouldStartWith("My Fo");
        probe.Title.ShouldNotContain("\n");
    }

    [TestCase("Forum.Example")]
    [TestCase("localhost")]
    [TestCase("10.0.0.1")]
    [TestCase("forum.example:8443")]
    public async Task A_host_that_is_not_normalised_is_never_contacted(string host)
    {
        var client = CreateClient();

        (await client.ProbeAsync(host, CancellationToken.None)).Kind.ShouldBe(DiscourseProbeKind.Unavailable);
        (await client.RequestDeviceCodeAsync(host, ClientId, PublicKey, Nonce, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.PollAsync(host, FakeDiscourseAuthorisationHandler.DeviceCode, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);

        _forum.Http.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_device_request_sends_exactly_the_six_fields_with_scope_read_and_oaep()
    {
        var result = await CreateClient().RequestDeviceCodeAsync(Host, ClientId, PublicKey, Nonce, CancellationToken.None);

        result.IsOk.ShouldBeTrue();
        result.Value.DeviceCode.ShouldBe(FakeDiscourseAuthorisationHandler.DeviceCode);
        result.Value.UserCode.ShouldBe(FakeDiscourseAuthorisationHandler.UserCode);
        result.Value.RequestToken.ShouldBe(FakeDiscourseAuthorisationHandler.RequestToken);
        result.Value.ExpiresInSeconds.ShouldBe(600);
        result.Value.IntervalSeconds.ShouldBe(5);
        result.Value.ToString().ShouldNotContain(FakeDiscourseAuthorisationHandler.DeviceCode);
        result.Value.ToString().ShouldNotContain(FakeDiscourseAuthorisationHandler.UserCode);
        var request = _forum.Http.RequestsFor("user-api-key/device.json").Single();
        request.HttpMethod.ShouldBe(HttpMethod.Post);
        request.Query.ShouldBeEmpty();
        request.Headers["Content-Type"].ShouldStartWith("application/json");
        var body = JsonNode.Parse(request.Body)!.AsObject();
        body.Select(pair => pair.Key).ShouldBe(["application_name", "client_id", "scopes", "public_key", "nonce", "padding"], ignoreOrder: true);
        body["application_name"]!.GetValue<string>().ShouldBe("Klacks Distill (read-only)");
        body["client_id"]!.GetValue<string>().ShouldBe(ClientId);
        body["scopes"]!.GetValue<string>().ShouldBe("read");
        body["public_key"]!.GetValue<string>().ShouldBe(PublicKey);
        body["nonce"]!.GetValue<string>().ShouldBe(Nonce);
        body["padding"]!.GetValue<string>().ShouldBe("oaep");
    }

    [TestCase("device_code", "AA11BB22CC33DD44EE55FF6677889900AA11BB22CC33DD44EE55FF6677889900")]
    [TestCase("device_code", "short")]
    [TestCase("user_code", "ABCD-EFG1")]
    [TestCase("user_code", "abcd-efgh")]
    [TestCase("user_code", "ABCDEFGH")]
    [TestCase("verification_uri_with_request", "https://forum.example/user-api-key/activate?request=bad token!")]
    [TestCase("verification_uri_with_request", "https://forum.example/user-api-key/activate?request=toolongtoken")]
    [TestCase("expires_in", "0")]
    [TestCase("expires_in", "-5")]
    [TestCase("expires_in", "soon")]
    [TestCase("interval", "-1")]
    public async Task A_device_answer_with_a_bad_device_code_user_code_or_request_token_is_failed(string field, string value)
    {
        var answer = JsonNode.Parse(_forum.DeviceJson)!.AsObject();
        answer[field] = field is "expires_in" or "interval" && int.TryParse(value, out var number) ? JsonValue.Create(number) : JsonValue.Create(value);
        _forum.DeviceJson = answer.ToJsonString();

        var result = await CreateClient().RequestDeviceCodeAsync(Host, ClientId, PublicKey, Nonce, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed);
        string.Join("\n", _logs.AllText).ShouldNotContain(value);
    }

    [TestCase("https://evil.example/user-api-key/activate?request=Ab-_9xYz")]
    [TestCase("https://forum.example/phish?request=Ab-_9xYz")]
    [TestCase("https://forum.example:444/user-api-key/activate?request=Ab-_9xYz")]
    [TestCase("http://forum.example/user-api-key/activate?request=Ab-_9xYz")]
    [TestCase("https://forum.example/user-api-key/activate?request=Ab-_9xYz&next=https://evil.example")]
    [TestCase("not a url")]
    [TestCase(null)]
    public async Task A_request_link_off_the_stored_host_or_path_gives_no_token(string? link)
    {
        var answer = JsonNode.Parse(_forum.DeviceJson)!.AsObject();
        answer["verification_uri_with_request"] = link;
        _forum.DeviceJson = answer.ToJsonString();

        var result = await CreateClient().RequestDeviceCodeAsync(Host, ClientId, PublicKey, Nonce, CancellationToken.None);

        result.IsOk.ShouldBeTrue();
        result.Value.RequestToken.ShouldBeNull();
    }

    [Test]
    public async Task Lifetime_and_interval_are_clamped()
    {
        var answer = JsonNode.Parse(_forum.DeviceJson)!.AsObject();
        answer["expires_in"] = 99999;
        answer["interval"] = 1;
        _forum.DeviceJson = answer.ToJsonString();

        var result = await CreateClient().RequestDeviceCodeAsync(Host, ClientId, PublicKey, Nonce, CancellationToken.None);

        result.Value!.ExpiresInSeconds.ShouldBe(600);
        result.Value.IntervalSeconds.ShouldBe(5);
    }

    [Test]
    public async Task A_403_on_the_device_request_is_read_scope_not_allowed()
    {
        _forum.DeviceAnswer = new FakeHttpAnswer(HttpStatusCode.Forbidden, "{\"error_type\":\"invalid_access\"}");

        (await CreateClient().RequestDeviceCodeAsync(Host, ClientId, PublicKey, Nonce, CancellationToken.None)).Kind
            .ShouldBe(NetworkCallKind.Forbidden);
    }

    [Test]
    public async Task The_poll_sends_only_the_device_code()
    {
        var result = await CreateClient().PollAsync(Host, FakeDiscourseAuthorisationHandler.DeviceCode, CancellationToken.None);

        result.IsOk.ShouldBeTrue();
        var request = _forum.PollRequests.Single();
        request.HttpMethod.ShouldBe(HttpMethod.Post);
        request.Query.ShouldBeEmpty();
        var body = JsonNode.Parse(request.Body)!.AsObject();
        body.Select(pair => pair.Key).ShouldBe(["device_code"]);
        body["device_code"]!.GetValue<string>().ShouldBe(FakeDiscourseAuthorisationHandler.DeviceCode);
    }

    [Test]
    public async Task A_device_code_of_the_wrong_shape_is_never_polled()
    {
        (await CreateClient().PollAsync(Host, "abc", CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);

        _forum.Http.Requests.ShouldBeEmpty();
    }

    [TestCase("{\"status\":\"authorization_pending\"}", "authorization_pending", false)]
    [TestCase("{\"status\":\"authorized\",\"payload\":\"QUJD\\nREVG\\n\"}", "authorized", true)]
    [TestCase("{\"status\":\"access_denied\"}", "access_denied", false)]
    [TestCase("{\"status\":\"expired_token\"}", "expired_token", false)]
    [TestCase("{\"status\":\"slow_down\"}", null, false)]
    [TestCase("{\"status\":\"authorized\"}", null, false)]
    [TestCase("{\"status\":5}", null, false)]
    [TestCase("[]", null, false)]
    public async Task Each_poll_status_is_mapped(string answer, string? status, bool hasPayload)
    {
        _forum.PollAnswer = FakeHttpAnswer.Json(answer);

        var result = await CreateClient().PollAsync(Host, FakeDiscourseAuthorisationHandler.DeviceCode, CancellationToken.None);

        if (status is null)
        {
            result.Kind.ShouldBe(NetworkCallKind.Failed);
            return;
        }

        result.IsOk.ShouldBeTrue();
        result.Value.Status.ShouldBe(status);
        (result.Value.Payload is not null).ShouldBe(hasPayload);
        result.Value.ToString().ShouldNotContain("QUJD");
    }

    [Test]
    public async Task A_429_carries_the_retry_after_capped()
    {
        _forum.PollAnswer = FakeHttpAnswer.WithStatus(HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "99999" });
        _forum.Http.On("site/basic-info.json", _ => FakeHttpAnswer.WithStatus(
            HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "12" }));
        var client = CreateClient();

        var poll = await client.PollAsync(Host, FakeDiscourseAuthorisationHandler.DeviceCode, CancellationToken.None);
        var probe = await client.ProbeAsync(Host, CancellationToken.None);

        poll.Kind.ShouldBe(NetworkCallKind.RateLimited);
        poll.RetryAfterSeconds.ShouldBe(BoundedJsonResponse.MaxRetryAfterSeconds);
        probe.Kind.ShouldBe(DiscourseProbeKind.RateLimited);
        probe.RetryAfterSeconds.ShouldBe(12);
    }

    [Test]
    public async Task No_request_carries_a_user_api_key_header_or_follows_a_redirect()
    {
        var redirect = new Dictionary<string, string> { ["Location"] = "https://evil.example/user-api-key/device.json" };
        _forum.DeviceAnswer = FakeHttpAnswer.WithStatus(HttpStatusCode.TemporaryRedirect, redirect);
        var client = CreateClient();

        await client.ProbeAsync(Host, CancellationToken.None);
        (await client.RequestDeviceCodeAsync(Host, ClientId, PublicKey, Nonce, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        await client.PollAsync(Host, FakeDiscourseAuthorisationHandler.DeviceCode, CancellationToken.None);

        _forum.Http.Requests.Count.ShouldBe(4);
        foreach (var request in _forum.Http.Requests)
        {
            request.Uri.Host.ShouldBe(Host);
            request.Headers.Keys.ShouldNotContain("User-Api-Key");
            request.Headers.Keys.ShouldNotContain("User-Api-Client-Id");
            request.Headers.Keys.ShouldNotContain("Cookie");
            request.Headers["User-Agent"].ShouldBe("Klacks.Distill");
        }
    }

    private DiscourseAuthorisationClient CreateClient()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ =>
        {
            var http = new HttpClient(new DiscourseAuthorisationGuardHandler { InnerHandler = _forum.Http }, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, DiscourseAuthorisationConstants.ClientOptions);
            return http;
        });
        return new DiscourseAuthorisationClient(
            factory, DiscourseAuthorisationConstants.ClientOptions, new CapturingLogger<DiscourseAuthorisationClient>(_logs));
    }
}
