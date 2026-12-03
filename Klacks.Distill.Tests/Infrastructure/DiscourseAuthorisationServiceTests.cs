// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;
using Klacks.Distill.Api.Infrastructure.Network;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The Discourse device authorisation end to end against the scripted forum: start (probe, then device request, link built on the
/// stored host), poll pacing, the terminal states, the decryption and protection of the key, the identity step and its retry, the
/// disposal of the RSA key at every end, and log lines without host, codes, nonce or key.
/// </summary>
[TestFixture]
public class DiscourseAuthorisationServiceTests
{
    private const string Host = FakeDiscourseAuthorisationHandler.Host;
    private const string Key = FakeDiscourseAuthorisationHandler.Key;
    private const string StoredClientId = "fedcba9876543210fedcba9876543210";
    private const int AfterDeadline = 601;

    private static readonly DateTime Now = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DiscourseAuthorisationOptions Options = new("My forum", SourceProcessingMode.Distill, true, "network-forum");
    private static readonly DiscourseIdentity Owner = new("7", "owner");

    private FakeDiscourseAuthorisationHandler _forum = null!;
    private DiscourseAuthorisationStore _store = null!;
    private IDiscourseIdentityLookup _lookup = null!;
    private ISecretProtector _protector = null!;
    private LogCapture _logs = null!;
    private DiscourseAuthorisationService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _forum = new FakeDiscourseAuthorisationHandler();
        _store = new DiscourseAuthorisationStore();
        _lookup = Substitute.For<IDiscourseIdentityLookup>();
        _lookup.CheckAsync(default, default!, default!, default).ReturnsForAnyArgs(new DiscourseIdentityCheck(DiscourseIdentityCheckKind.Found, Owner));
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _logs = new LogCapture();
        _service = CreateService();
    }

    [TearDown]
    public void TearDown() => _forum.Dispose();

    [Test]
    public async Task Start_probes_then_requests_and_returns_the_built_activation_link()
    {
        var answer = JsonNode.Parse(_forum.DeviceJson)!.AsObject();
        answer["verification_uri"] = "https://evil.example/user-api-key/activate";
        _forum.DeviceJson = answer.ToJsonString();

        var start = await StartAsync();

        start.Result.ShouldBe(StartDiscourseAuthorisationResult.Started);
        start.AttemptId.ShouldNotBeNull();
        start.UserCode.ShouldBe(FakeDiscourseAuthorisationHandler.UserCode);
        start.ActivationUrl.ShouldBe($"https://{Host}/user-api-key/activate?request={FakeDiscourseAuthorisationHandler.RequestToken}");
        start.ExpiresInSeconds.ShouldBe(600);
        start.PollIntervalSeconds.ShouldBe(5);
        start.ToString().ShouldNotContain(FakeDiscourseAuthorisationHandler.UserCode);
        _forum.Http.Requests.Select(request => request.Path).ShouldBe(["site/basic-info.json", "user-api-key/new", "user-api-key/device.json"]);
        _forum.PostedPublicKey.ShouldStartWith("-----BEGIN PUBLIC KEY-----");
        _forum.PostedNonce.ShouldMatch("^[0-9a-f]{32}$");
        var clientId = JsonNode.Parse(_forum.Http.RequestsFor("user-api-key/device.json").Single().Body)!["client_id"]!.GetValue<string>();
        clientId.ShouldMatch("^[0-9a-f]{32}$");
    }

    [Test]
    public async Task The_request_token_is_used_only_when_its_url_matches_the_stored_host()
    {
        var answer = JsonNode.Parse(_forum.DeviceJson)!.AsObject();
        answer["verification_uri_with_request"] = $"https://evil.example/user-api-key/activate?request={FakeDiscourseAuthorisationHandler.RequestToken}";
        _forum.DeviceJson = answer.ToJsonString();

        var start = await StartAsync();

        start.ActivationUrl.ShouldBe($"https://{Host}/user-api-key/activate");
    }

    [Test]
    public async Task A_renewal_requests_the_key_for_the_stored_client_id()
    {
        var accountId = Guid.NewGuid();

        (await _service.StartAsync(Host, Options, accountId, StoredClientId, CancellationToken.None)).Result
            .ShouldBe(StartDiscourseAuthorisationResult.Started);

        JsonNode.Parse(_forum.Http.RequestsFor("user-api-key/device.json").Single().Body)!["client_id"]!.GetValue<string>()
            .ShouldBe(StoredClientId);
    }

    [TestCase("forum.example/")]
    [TestCase("Forum.Example")]
    [TestCase("localhost")]
    public async Task A_host_that_is_not_normalised_is_invalid_and_never_contacted(string host)
    {
        (await _service.StartAsync(host, Options, null, null, CancellationToken.None)).Result.ShouldBe(StartDiscourseAuthorisationResult.InvalidForum);

        _forum.Http.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_stored_client_id_of_the_wrong_shape_is_never_sent()
    {
        (await _service.StartAsync(Host, Options, Guid.NewGuid(), "not-hex", CancellationToken.None)).Result
            .ShouldBe(StartDiscourseAuthorisationResult.InvalidForum);

        _forum.Http.Requests.ShouldBeEmpty();
    }

    [TestCase("info-404", StartDiscourseAuthorisationResult.NotDiscourse)]
    [TestCase("no-device-code", StartDiscourseAuthorisationResult.NoDeviceCode)]
    [TestCase("info-429", StartDiscourseAuthorisationResult.RateLimited)]
    [TestCase("info-500", StartDiscourseAuthorisationResult.ServerUnavailable)]
    public async Task A_failed_probe_sends_no_device_request(string scenario, StartDiscourseAuthorisationResult expected)
    {
        switch (scenario)
        {
            case "info-404": _forum.Http.On("site/basic-info.json", _ => FakeHttpAnswer.WithStatus(HttpStatusCode.NotFound)); break;
            case "no-device-code": _forum.ProbeHeaders.Remove("auth-api-device-code"); break;
            case "info-429":
                _forum.Http.On("site/basic-info.json", _ => FakeHttpAnswer.WithStatus(
                    HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "40" }));
                break;
            case "info-500": _forum.Http.On("site/basic-info.json", _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError)); break;
        }

        var start = await StartAsync();

        start.Result.ShouldBe(expected);
        start.AttemptId.ShouldBeNull();
        if (expected == StartDiscourseAuthorisationResult.RateLimited)
        {
            start.RetryAfterSeconds.ShouldBe(40);
        }

        _forum.Http.RequestsFor("user-api-key/device.json").ShouldBeEmpty();
        _store.TryReserve(Now).ShouldBeTrue();
    }

    [TestCase(HttpStatusCode.Forbidden, StartDiscourseAuthorisationResult.ScopeNotAllowed)]
    [TestCase(HttpStatusCode.TooManyRequests, StartDiscourseAuthorisationResult.RateLimited)]
    [TestCase(HttpStatusCode.InternalServerError, StartDiscourseAuthorisationResult.ServerUnavailable)]
    public async Task A_refused_device_request_stores_nothing(HttpStatusCode status, StartDiscourseAuthorisationResult expected)
    {
        _forum.DeviceAnswer = new FakeHttpAnswer(status, "{\"error_type\":\"invalid_access\"}");

        var start = await StartAsync();

        start.Result.ShouldBe(expected);
        start.AttemptId.ShouldBeNull();
        _store.TryReserve(Now).ShouldBeTrue();
    }

    [Test]
    public async Task A_device_answer_of_the_wrong_shape_is_server_unavailable()
    {
        var answer = JsonNode.Parse(_forum.DeviceJson)!.AsObject();
        answer["user_code"] = "phish-me";
        _forum.DeviceJson = answer.ToJsonString();

        (await StartAsync()).Result.ShouldBe(StartDiscourseAuthorisationResult.ServerUnavailable);
    }

    [Test]
    public async Task A_fourth_start_is_too_many_pending_and_contacts_no_forum()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            (await StartAsync()).Result.ShouldBe(StartDiscourseAuthorisationResult.Started);
        }

        var before = _forum.Http.Requests.Count;

        (await StartAsync()).Result.ShouldBe(StartDiscourseAuthorisationResult.TooManyPending);
        _forum.Http.Requests.Count.ShouldBe(before);
    }

    [Test]
    public async Task Polling_faster_than_the_interval_does_not_reach_the_forum()
    {
        var id = (await StartAsync()).AttemptId!.Value;

        (await _service.PollAsync(id, Now.AddSeconds(1), CancellationToken.None))!.State.ShouldBe(DiscourseAuthorisationState.Pending);
        _forum.PollRequests.ShouldBeEmpty();
        (await _service.PollAsync(id, Now.AddSeconds(5), CancellationToken.None))!.State.ShouldBe(DiscourseAuthorisationState.Pending);
        _forum.PollRequests.Count.ShouldBe(1);
        (await _service.PollAsync(id, Now.AddSeconds(9), CancellationToken.None))!.State.ShouldBe(DiscourseAuthorisationState.Pending);
        _forum.PollRequests.Count.ShouldBe(1);
        (await _service.PollAsync(id, Now.AddSeconds(10), CancellationToken.None))!.State.ShouldBe(DiscourseAuthorisationState.Pending);
        _forum.PollRequests.Count.ShouldBe(2);
    }

    [TestCase("access_denied", DiscourseAuthorisationState.Denied)]
    [TestCase("expired_token", DiscourseAuthorisationState.Expired)]
    public async Task Denied_and_expired_remove_the_attempt(string status, DiscourseAuthorisationState expected)
    {
        var id = (await StartAsync()).AttemptId!.Value;
        var pending = _store.Get(id, Now)!;
        _forum.PollStatus = status;

        (await _service.PollAsync(id, Now.AddSeconds(5), CancellationToken.None))!.State.ShouldBe(expected);

        (await _service.PollAsync(id, Now.AddSeconds(10), CancellationToken.None)).ShouldBeNull();
        pending.IsDisposed.ShouldBeTrue();
    }

    [Test]
    public async Task The_deadline_ends_the_attempt_as_expired_without_a_forum_call()
    {
        var id = (await StartAsync()).AttemptId!.Value;

        (await _service.PollAsync(id, Now.AddSeconds(AfterDeadline), CancellationToken.None))!.State.ShouldBe(DiscourseAuthorisationState.Expired);

        _forum.PollRequests.ShouldBeEmpty();
        (await _service.PollAsync(id, Now.AddSeconds(AfterDeadline), CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_poll_after_the_grace_finds_nothing_and_the_key_is_disposed()
    {
        var start = await StartAsync();
        var pending = await PendingOf(start);
        var graceSeconds = start.PollIntervalSeconds * DiscourseDefaults.ExpiredGracePollIntervals;

        (await _service.PollAsync(start.AttemptId!.Value, Now.AddSeconds(600 + graceSeconds + 1), CancellationToken.None)).ShouldBeNull();
        pending.IsDisposed.ShouldBeTrue();
    }

    [Test]
    public async Task An_authorized_payload_is_decrypted_and_handed_on_once()
    {
        var id = (await StartAsync()).AttemptId!.Value;
        _forum.PollStatus = "authorized";

        var outcome = await _service.PollAsync(id, Now.AddSeconds(5), CancellationToken.None);

        outcome!.State.ShouldBe(DiscourseAuthorisationState.Pending);
        var attempt = outcome.Authorised.ShouldNotBeNull();
        attempt.AttemptId.ShouldBe(id);
        attempt.Host.ShouldBe(Host);
        attempt.ClientId.ShouldMatch("^[0-9a-f]{32}$");
        attempt.ForumTitle.ShouldBe("Forum Title");
        attempt.Identity.ShouldBe(Owner);
        attempt.Options.ShouldBe(Options);
        attempt.RenewAccountId.ShouldBeNull();
        attempt.ProtectedKey.ShouldNotBe(Key);
        _protector.Unprotect(attempt.ProtectedKey).ShouldBe(Key);
        attempt.ToString().ShouldNotContain(Host);

        var again = await _service.PollAsync(id, Now.AddSeconds(20), CancellationToken.None);
        again!.State.ShouldBe(DiscourseAuthorisationState.Pending);
        again.Authorised.ShouldBeNull();
        _forum.PollRequests.Count.ShouldBe(1);

        var pending = _store.Get(id, Now.AddSeconds(20))!;
        _service.Complete(id).ShouldBeTrue();
        _service.Complete(id).ShouldBeFalse();
        pending.IsDisposed.ShouldBeTrue();
        (await _service.PollAsync(id, Now.AddSeconds(30), CancellationToken.None)).ShouldBeNull();
    }

    [TestCase("{\"key\":\"0123456789abcdef0123456789abcdef\",\"nonce\":\"ffffffffffffffffffffffffffffffff\",\"push\":false,\"api\":4}")]
    [TestCase("{\"key\":\"short\",\"nonce\":\"NONCE\",\"push\":false,\"api\":4}")]
    [TestCase("{\"key\":\"0123456789abcdef0123456789abcdef\",\"nonce\":\"NONCE\",\"push\":false,\"api\":3}")]
    public async Task A_bad_payload_is_failed_and_stores_nothing(string payloadTemplate)
    {
        var id = (await StartAsync()).AttemptId!.Value;
        var pending = _store.Get(id, Now)!;
        _forum.PayloadJson = payloadTemplate.Replace("NONCE", _forum.PostedNonce, StringComparison.Ordinal);
        _forum.PollStatus = "authorized";

        (await _service.PollAsync(id, Now.AddSeconds(5), CancellationToken.None))!.State.ShouldBe(DiscourseAuthorisationState.Failed);

        await _lookup.DidNotReceiveWithAnyArgs().CheckAsync(default, default!, default!, default);
        pending.ProtectedKey.ShouldBeNull();
        pending.IsDisposed.ShouldBeTrue();
        (await _service.PollAsync(id, Now.AddSeconds(10), CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task Every_end_disposes_the_rsa_key()
    {
        var cancelled = await PendingOf(await StartAsync());
        _service.Cancel(cancelled.Id);
        cancelled.IsDisposed.ShouldBeTrue();

        var expired = await PendingOf(await StartAsync());
        await _service.PollAsync(expired.Id, Now.AddSeconds(700), CancellationToken.None);
        expired.IsDisposed.ShouldBeTrue();

        _lookup.CheckAsync(default, default!, default!, default).ReturnsForAnyArgs(new DiscourseIdentityCheck(DiscourseIdentityCheckKind.KeyRefused));
        _forum.PollStatus = "authorized";
        var refused = await PendingOf(await StartAsync());
        (await _service.PollAsync(refused.Id, Now.AddSeconds(5), CancellationToken.None))!.State.ShouldBe(DiscourseAuthorisationState.Failed);
        refused.IsDisposed.ShouldBeTrue();

        _service.Cancel(Guid.NewGuid());
    }

    [Test]
    public async Task An_identity_rate_limit_after_authorisation_keeps_the_protected_key_and_retries_only_the_identity_call()
    {
        _lookup.CheckAsync(default, default!, default!, default).ReturnsForAnyArgs(
            new DiscourseIdentityCheck(DiscourseIdentityCheckKind.RateLimited, RetryAfterSeconds: 30),
            new DiscourseIdentityCheck(DiscourseIdentityCheckKind.Unavailable),
            new DiscourseIdentityCheck(DiscourseIdentityCheckKind.Found, Owner));
        var id = (await StartAsync()).AttemptId!.Value;
        _forum.PollStatus = "authorized";

        var limited = await _service.PollAsync(id, Now.AddSeconds(5), CancellationToken.None);
        limited!.State.ShouldBe(DiscourseAuthorisationState.RateLimited);
        limited.RetryAfterSeconds.ShouldBe(30);
        _store.Get(id, Now.AddSeconds(5))!.ProtectedKey.ShouldNotBeNull();

        (await _service.PollAsync(id, Now.AddSeconds(20), CancellationToken.None))!.State.ShouldBe(DiscourseAuthorisationState.Pending);
        await _lookup.ReceivedWithAnyArgs(1).CheckAsync(default, default!, default!, default);

        (await _service.PollAsync(id, Now.AddSeconds(35), CancellationToken.None))!.Authorised.ShouldBeNull();
        var found = await _service.PollAsync(id, Now.AddSeconds(40), CancellationToken.None);

        found!.Authorised.ShouldNotBeNull();
        _forum.PollRequests.Count.ShouldBe(1);
        await _lookup.ReceivedWithAnyArgs(3).CheckAsync(default, default!, default!, default);
    }

    [Test]
    public async Task An_unavailable_identity_until_the_deadline_is_failed()
    {
        _lookup.CheckAsync(default, default!, default!, default).ReturnsForAnyArgs(new DiscourseIdentityCheck(DiscourseIdentityCheckKind.Unavailable));
        var id = (await StartAsync()).AttemptId!.Value;
        _forum.PollStatus = "authorized";

        (await _service.PollAsync(id, Now.AddSeconds(5), CancellationToken.None))!.State.ShouldBe(DiscourseAuthorisationState.Pending);

        (await _service.PollAsync(id, Now.AddSeconds(AfterDeadline), CancellationToken.None))!.State.ShouldBe(DiscourseAuthorisationState.Failed);
    }

    [Test]
    public async Task The_plain_key_is_protected_before_the_identity_call_and_never_kept()
    {
        var renewId = Guid.NewGuid();
        string? protectedAtCall = null;
        PendingDiscourseAuthorisation? pending = null;
        _lookup.CheckAsync(default, default!, default!, default).ReturnsForAnyArgs(call =>
        {
            protectedAtCall = pending!.ProtectedKey;
            return new DiscourseIdentityCheck(DiscourseIdentityCheckKind.RateLimited, RetryAfterSeconds: 10);
        });
        var id = (await _service.StartAsync(Host, Options, renewId, StoredClientId, CancellationToken.None)).AttemptId!.Value;
        pending = _store.Get(id, Now);
        _forum.PollStatus = "authorized";

        await _service.PollAsync(id, Now.AddSeconds(5), CancellationToken.None);

        await _lookup.Received(1).CheckAsync(renewId, Host, Key, Arg.Any<CancellationToken>());
        protectedAtCall.ShouldNotBeNull();
        protectedAtCall.ShouldNotBe(Key);
        _protector.Unprotect(protectedAtCall).ShouldBe(Key);
        pending!.ProtectedKey.ShouldBe(protectedAtCall);
    }

    [Test]
    public async Task A_second_poll_while_one_runs_answers_pending_without_reaching_the_forum()
    {
        var gate = new TaskCompletionSource<DiscourseIdentityCheck>();
        _lookup.CheckAsync(default, default!, default!, default).ReturnsForAnyArgs(_ => gate.Task);
        var id = (await StartAsync()).AttemptId!.Value;
        _forum.PollStatus = "authorized";

        var first = _service.PollAsync(id, Now.AddSeconds(5), CancellationToken.None);
        var second = await _service.PollAsync(id, Now.AddSeconds(30), CancellationToken.None);
        gate.SetResult(new DiscourseIdentityCheck(DiscourseIdentityCheckKind.Found, Owner));

        second!.State.ShouldBe(DiscourseAuthorisationState.Pending);
        second.Authorised.ShouldBeNull();
        (await first)!.Authorised.ShouldNotBeNull();
        _forum.PollRequests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_forum_rate_limit_on_the_poll_keeps_the_attempt()
    {
        var id = (await StartAsync()).AttemptId!.Value;
        _forum.PollAnswer = FakeHttpAnswer.WithStatus(HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "50" });

        var limited = await _service.PollAsync(id, Now.AddSeconds(5), CancellationToken.None);

        limited!.State.ShouldBe(DiscourseAuthorisationState.RateLimited);
        limited.RetryAfterSeconds.ShouldBe(50);
        (await _service.PollAsync(id, Now.AddSeconds(30), CancellationToken.None))!.State.ShouldBe(DiscourseAuthorisationState.Pending);
        _forum.PollRequests.Count.ShouldBe(1);
    }

    [Test]
    public async Task Log_lines_carry_no_host_code_nonce_or_key()
    {
        var id = (await StartAsync()).AttemptId!.Value;
        _forum.PollAnswer = FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError);
        await _service.PollAsync(id, Now.AddSeconds(5), CancellationToken.None);
        _forum.PollAnswer = null;
        _forum.PollStatus = "authorized";
        _forum.PayloadJson = "{\"key\":\"" + Key + "\",\"nonce\":\"wrong\",\"api\":4}";
        await _service.PollAsync(id, Now.AddSeconds(10), CancellationToken.None);
        _forum.Http.On("site/basic-info.json", _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));
        await StartAsync();

        var logged = string.Join("\n", _logs.AllText);
        _logs.Entries.ShouldNotBeEmpty();
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain(Key);
        logged.ShouldNotContain(FakeDiscourseAuthorisationHandler.DeviceCode);
        logged.ShouldNotContain(FakeDiscourseAuthorisationHandler.UserCode);
        logged.ShouldNotContain(FakeDiscourseAuthorisationHandler.RequestToken);
        logged.ShouldNotContain(_forum.PostedNonce!);
    }

    [Test]
    public async Task Concurrent_starts_never_exceed_the_pending_limit_and_never_probe_beyond_it()
    {
        var gate = new GateHandler(_forum.Http, "user-api-key/new");
        var service = CreateService(gate);

        var starts = Enumerable.Range(0, 5).Select(_ => Task.Run(() => service.StartAsync(Host, Options, null, null, CancellationToken.None))).ToList();
        await gate.WaitUntilHeldAsync(3);
        await Task.Delay(TimeSpan.FromMilliseconds(200));
        gate.Release();
        var results = (await Task.WhenAll(starts)).Select(start => start.Result).ToList();

        results.Count(result => result == StartDiscourseAuthorisationResult.Started).ShouldBe(3);
        results.Count(result => result == StartDiscourseAuthorisationResult.TooManyPending).ShouldBe(2);
        _forum.Http.RequestsFor("user-api-key/new").Count.ShouldBe(3);
        _forum.Http.RequestsFor("user-api-key/device.json").Count.ShouldBe(3);
    }

    [Test]
    public async Task A_failed_start_gives_its_slot_back_on_every_path()
    {
        _forum.Http.On("user-api-key/new", _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));
        for (var attempt = 0; attempt < 5; attempt++)
        {
            (await StartAsync()).Result.ShouldBe(StartDiscourseAuthorisationResult.ServerUnavailable);
        }

        _forum.Http.On("user-api-key/new", _ => FakeHttpAnswer.WithStatus(HttpStatusCode.OK, _forum.ProbeHeaders));
        _forum.DeviceAnswer = new FakeHttpAnswer(HttpStatusCode.TooManyRequests, "{}");
        for (var attempt = 0; attempt < 5; attempt++)
        {
            (await StartAsync()).Result.ShouldBe(StartDiscourseAuthorisationResult.RateLimited);
        }

        _forum.DeviceAnswer = null;
        (await StartAsync()).Result.ShouldBe(StartDiscourseAuthorisationResult.Started);
    }

    private async Task<PendingDiscourseAuthorisation> PendingOf(DiscourseAuthorisationStart start)
    {
        await Task.CompletedTask;
        return _store.Get(start.AttemptId!.Value, Now)!;
    }

    private Task<DiscourseAuthorisationStart> StartAsync() => _service.StartAsync(Host, Options, null, null, CancellationToken.None);

    private DiscourseAuthorisationService CreateService(HttpMessageHandler? inner = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ =>
        {
            var http = new HttpClient(new DiscourseAuthorisationGuardHandler { InnerHandler = inner ?? _forum.Http }, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, DiscourseAuthorisationConstants.ClientOptions);
            return http;
        });
        var client = new DiscourseAuthorisationClient(
            factory, DiscourseAuthorisationConstants.ClientOptions, new CapturingLogger<DiscourseAuthorisationClient>(_logs));
        return new DiscourseAuthorisationService(
            client, _store, _lookup, _protector, new FixedClock(Now), new CapturingLogger<DiscourseAuthorisationService>(_logs));
    }
}
