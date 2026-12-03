// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Reflection;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Misskey;
using Klacks.Distill.Api.Infrastructure.Network;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The MiAuth authorisation end to end against the fake Misskey server behind the real guard: start (meta probe, then a consent
/// address built only from the host, a fresh session and constants), poll pacing, the one-shot check (never cancelled by the caller,
/// so a handed-out token is never lost), the protection of the token before the probe, the probe results, the deadline, and log
/// lines and string forms without host, session, token or user.
/// </summary>
[TestFixture]
public class MisskeyAuthorisationServiceTests
{
    private const string Host = "misskey.example";
    private const string Token = "abcdefghij0123456789ABCDEFGHIJ01";
    private const string OwnId = MisskeyTestJson.OwnUserId;
    private const string OwnName = "owner-name-marker";
    private const string ServerName = "Server Name Marker";
    private const string MetaPath = "api/meta";
    private const string ListPath = "api/i/notifications";
    private const int AfterDeadline = 601;

    private static readonly DateTime Now = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
    private static readonly MisskeyAuthorisationOptions Options = new("My server", SourceProcessingMode.Distill, true, "network-misskey");

    private FakeMisskeyHttpHandler _server = null!;
    private MisskeyAuthorisationStore _store = null!;
    private ISecretProtector _protector = null!;
    private LogCapture _logs = null!;
    private MisskeyAuthorisationService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _server = new FakeMisskeyHttpHandler();
        _server.OnJson(MetaPath, MisskeyTestJson.Meta(name: ServerName));
        _server.OnJson(ListPath, MisskeyTestJson.List());
        _store = new MisskeyAuthorisationStore();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _logs = new LogCapture();
        _service = CreateService();
    }

    [TearDown]
    public void TearDown() => _server.Dispose();

    [Test]
    public async Task Start_probes_meta_then_returns_a_url_built_only_from_host_session_and_constants()
    {
        var start = await StartAsync();

        start.Result.ShouldBe(StartMisskeyAuthorisationResult.Started);
        start.AttemptId.ShouldNotBeNull();
        start.ExpiresInSeconds.ShouldBe(600);
        start.PollIntervalSeconds.ShouldBe(5);
        var url = new Uri(start.AuthorizeUrl!);
        url.Scheme.ShouldBe(Uri.UriSchemeHttps);
        url.Host.ShouldBe(Host);
        url.IsDefaultPort.ShouldBeTrue();
        url.AbsolutePath.ShouldBe("/miauth/" + SessionOf(start));
        url.Fragment.ShouldBeEmpty();
        url.UserInfo.ShouldBeEmpty();
        var query = QueryHelpers.ParseQuery(url.Query);
        query.Keys.Order(StringComparer.Ordinal).ShouldBe(["name", "permission"]);
        query["name"].ToString().ShouldBe("Klacks Distill (read-only)");
        query["permission"].ToString().ShouldBe("read:notifications,read:chat");
        _server.Requests.Select(request => request.Path).ShouldBe([MetaPath]);
        _server.Requests.Single().AuthorizationScheme.ShouldBeNull();
    }

    [Test]
    public async Task The_string_form_of_a_start_shows_no_url_or_session()
    {
        var start = await StartAsync();

        var text = start.ToString();

        text.ShouldContain(start.AttemptId!.Value.ToString());
        text.ShouldNotContain(Host);
        text.ShouldNotContain(SessionOf(start));
    }

    [Test]
    public async Task Each_attempt_gets_a_new_v4_session()
    {
        var sessions = new List<string>();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            sessions.Add(SessionOf(await StartAsync()));
        }

        sessions.Distinct(StringComparer.Ordinal).Count().ShouldBe(3);
        sessions.ShouldAllBe(session => System.Text.RegularExpressions.Regex.IsMatch(
            session, "^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$"));
    }

    [TestCase("other-host", StartMisskeyAuthorisationResult.NotMisskey)]
    [TestCase("no-version", StartMisskeyAuthorisationResult.NotMisskey)]
    [TestCase("not-an-object", StartMisskeyAuthorisationResult.NotMisskey)]
    [TestCase("too-old", StartMisskeyAuthorisationResult.TooOld)]
    [TestCase("rate-limited", StartMisskeyAuthorisationResult.RateLimited)]
    [TestCase("server-error", StartMisskeyAuthorisationResult.ServerUnavailable)]
    [TestCase("not-found", StartMisskeyAuthorisationResult.NotMisskey)]
    [TestCase("redirect", StartMisskeyAuthorisationResult.ServerUnavailable)]
    public async Task A_failed_or_too_old_probe_stores_nothing(string scenario, StartMisskeyAuthorisationResult expected)
    {
        switch (scenario)
        {
            case "other-host": _server.OnJson(MetaPath, MisskeyTestJson.Meta(uri: "https://other.example")); break;
            case "no-version": _server.OnJson(MetaPath, MisskeyTestJson.Meta(version: null)); break;
            case "not-an-object": _server.OnJson(MetaPath, "[]"); break;
            case "too-old": _server.OnJson(MetaPath, MisskeyTestJson.Meta(version: "13.13.2")); break;
            case "rate-limited":
                _server.On(MetaPath, _ => FakeHttpAnswer.WithStatus(
                    HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "40" }));
                break;
            case "server-error": _server.On(MetaPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError)); break;
            case "not-found": _server.On(MetaPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.NotFound)); break;
            case "redirect": _server.On(MetaPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.Found)); break;
        }

        var start = await StartAsync();

        start.Result.ShouldBe(expected);
        start.AttemptId.ShouldBeNull();
        start.AuthorizeUrl.ShouldBeNull();
        start.RetryAfterSeconds.ShouldBe(expected == StartMisskeyAuthorisationResult.RateLimited ? 40 : null);
        Enumerable.Range(0, 3).ShouldAllBe(_ => _store.TryReserve(Now));
    }

    [Test]
    public async Task An_unparsable_version_of_a_fork_is_accepted()
    {
        _server.OnJson(MetaPath, MisskeyTestJson.Meta(version: "2024.11.0-fork.3+build"));

        (await StartAsync()).Result.ShouldBe(StartMisskeyAuthorisationResult.Started);
    }

    [TestCase("misskey.example/")]
    [TestCase("Misskey.Example")]
    [TestCase("localhost")]
    [TestCase("")]
    public async Task A_host_that_is_not_normalised_is_invalid_and_never_contacted(string host)
    {
        (await _service.StartAsync(host, Options, null, CancellationToken.None)).Result.ShouldBe(StartMisskeyAuthorisationResult.InvalidServer);

        _server.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_fourth_start_is_too_many_pending_and_contacts_no_server()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            (await StartAsync()).Result.ShouldBe(StartMisskeyAuthorisationResult.Started);
        }

        (await StartAsync()).Result.ShouldBe(StartMisskeyAuthorisationResult.TooManyPending);
        _server.Requests.Count.ShouldBe(3);
    }

    [Test]
    public async Task A_failed_start_gives_its_slot_back()
    {
        _server.On(MetaPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));
        for (var attempt = 0; attempt < 5; attempt++)
        {
            (await StartAsync()).Result.ShouldBe(StartMisskeyAuthorisationResult.ServerUnavailable);
        }

        _server.OnJson(MetaPath, MisskeyTestJson.Meta());
        (await StartAsync()).Result.ShouldBe(StartMisskeyAuthorisationResult.Started);
    }

    [Test]
    public async Task Polling_faster_than_five_seconds_does_not_reach_the_server()
    {
        var start = await StartAsync();
        var id = start.AttemptId!.Value;
        _server.OnJson(CheckPath(start), MisskeyTestJson.CheckPending());

        (await PollAsync(id, 1))!.State.ShouldBe(MisskeyAuthorisationState.Pending);
        _server.RequestsFor(CheckPath(start)).ShouldBeEmpty();
        (await PollAsync(id, 5))!.State.ShouldBe(MisskeyAuthorisationState.Pending);
        _server.RequestsFor(CheckPath(start)).Count.ShouldBe(1);
        (await PollAsync(id, 9))!.State.ShouldBe(MisskeyAuthorisationState.Pending);
        _server.RequestsFor(CheckPath(start)).Count.ShouldBe(1);
        (await PollAsync(id, 10))!.State.ShouldBe(MisskeyAuthorisationState.Pending);
        _server.RequestsFor(CheckPath(start)).Count.ShouldBe(2);
        _server.RequestsFor(CheckPath(start)).ShouldAllBe(request => request.AuthorizationScheme == null && request.Body.Length == 0);
    }

    [Test]
    public async Task Ok_false_stays_pending_until_the_deadline_then_expired()
    {
        var start = await StartAsync();
        var id = start.AttemptId!.Value;
        _server.OnJson(CheckPath(start), MisskeyTestJson.CheckPending());

        (await PollAsync(id, 5))!.State.ShouldBe(MisskeyAuthorisationState.Pending);
        (await PollAsync(id, 300))!.State.ShouldBe(MisskeyAuthorisationState.Pending);
        var checks = _server.RequestsFor(CheckPath(start)).Count;

        (await PollAsync(id, AfterDeadline))!.State.ShouldBe(MisskeyAuthorisationState.Expired);

        _server.RequestsFor(CheckPath(start)).Count.ShouldBe(checks);
        (await PollAsync(id, AfterDeadline + 1)).ShouldBeNull();
    }

    [Test]
    public async Task A_poll_just_after_the_deadline_still_reports_the_end()
    {
        var id = (await StartAsync()).AttemptId!.Value;

        (await PollAsync(id, AfterDeadline))!.State.ShouldBe(MisskeyAuthorisationState.Expired);
        (await PollAsync(id, AfterDeadline)).ShouldBeNull();
    }

    [Test]
    public async Task A_poll_after_the_grace_finds_nothing()
    {
        var id = (await StartAsync()).AttemptId!.Value;

        (await PollAsync(id, 600 + MisskeyDefaults.ExpiredGraceSeconds + 1)).ShouldBeNull();
    }

    [Test]
    public async Task A_token_that_arrived_before_the_deadline_is_reported_failed_just_after_it()
    {
        var start = await StartAsync();
        var id = start.AttemptId!.Value;
        _server.OnJson(CheckPath(start), MisskeyTestJson.CheckOk(token: Token, userId: OwnId, username: OwnName));
        _server.On(ListPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));
        (await PollAsync(id, 5))!.State.ShouldBe(MisskeyAuthorisationState.Pending);
        _store.Get(id, Now.AddSeconds(5))!.ProtectedToken.ShouldNotBeNull();

        (await PollAsync(id, AfterDeadline))!.State.ShouldBe(MisskeyAuthorisationState.Failed);
        (await PollAsync(id, AfterDeadline)).ShouldBeNull();
    }

    [Test]
    public async Task A_failing_check_until_the_deadline_is_failed()
    {
        var start = await StartAsync();
        var id = start.AttemptId!.Value;
        _server.On(CheckPath(start), _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));

        (await PollAsync(id, 5))!.State.ShouldBe(MisskeyAuthorisationState.Pending);

        (await PollAsync(id, AfterDeadline))!.State.ShouldBe(MisskeyAuthorisationState.Failed);
    }

    [Test]
    public async Task A_rate_limited_check_keeps_the_attempt_and_waits()
    {
        var start = await StartAsync();
        var id = start.AttemptId!.Value;
        _server.On(CheckPath(start), _ => FakeHttpAnswer.WithStatus(
            HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "30" }));

        var limited = await PollAsync(id, 5);

        limited!.State.ShouldBe(MisskeyAuthorisationState.RateLimited);
        limited.RetryAfterSeconds.ShouldBe(30);
        (await PollAsync(id, 20))!.State.ShouldBe(MisskeyAuthorisationState.Pending);
        _server.RequestsFor(CheckPath(start)).Count.ShouldBe(1);
        await PollAsync(id, 35);
        _server.RequestsFor(CheckPath(start)).Count.ShouldBe(2);
    }

    [Test]
    public async Task An_approved_attempt_is_probed_in_the_same_poll_and_handed_on_once()
    {
        var renewId = Guid.NewGuid();
        var start = await _service.StartAsync(Host, Options, renewId, CancellationToken.None);
        var id = start.AttemptId!.Value;
        _server.OnJson(CheckPath(start), MisskeyTestJson.CheckOk(token: Token, userId: OwnId, username: OwnName));

        var outcome = await PollAsync(id, 5);

        outcome!.State.ShouldBe(MisskeyAuthorisationState.Pending);
        var attempt = outcome.Authorised.ShouldNotBeNull();
        attempt.AttemptId.ShouldBe(id);
        attempt.Host.ShouldBe(Host);
        attempt.Identity.ShouldBe(new MisskeyIdentity(OwnId, OwnName));
        attempt.Options.ShouldBe(Options);
        attempt.RenewAccountId.ShouldBe(renewId);
        attempt.ProtectedToken.ShouldNotBe(Token);
        _protector.Unprotect(attempt.ProtectedToken).ShouldBe(Token);
        _server.RequestsFor(ListPath).Single().AuthorizationParameter.ShouldBe(Token);
        foreach (var hidden in new[] { Host, Token, OwnId, OwnName, ServerName, attempt.ProtectedToken })
        {
            attempt.ToString().ShouldNotContain(hidden);
            outcome.ToString().ShouldNotContain(hidden);
        }

        var again = await PollAsync(id, 20);
        again!.State.ShouldBe(MisskeyAuthorisationState.Pending);
        again.Authorised.ShouldBeNull();
        _server.RequestsFor(CheckPath(start)).Count.ShouldBe(1);
        _server.RequestsFor(ListPath).Count.ShouldBe(1);

        _service.Complete(id).ShouldBeTrue();
        _service.Complete(id).ShouldBeFalse();
        (await PollAsync(id, 30)).ShouldBeNull();
    }

    [Test]
    public async Task A_token_is_protected_before_the_probe_and_the_plain_string_is_never_kept()
    {
        var start = await StartAsync();
        var id = start.AttemptId!.Value;
        var pending = _store.Get(id, Now)!;
        string? protectedAtProbe = null;
        _server.OnJson(CheckPath(start), MisskeyTestJson.CheckOk(token: Token, userId: OwnId, username: OwnName));
        _server.On(ListPath, _ =>
        {
            protectedAtProbe = pending.ProtectedToken;
            return FakeHttpAnswer.WithStatus(HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "10" });
        });

        await PollAsync(id, 5);

        protectedAtProbe.ShouldNotBeNull();
        protectedAtProbe.ShouldNotBe(Token);
        _protector.Unprotect(protectedAtProbe).ShouldBe(Token);
        pending.ProtectedToken.ShouldBe(protectedAtProbe);
        pending.Identity.ShouldBe(new MisskeyIdentity(OwnId, OwnName));
        StringValuesOf(pending).ShouldNotContain(Token);
    }

    [Test]
    public async Task A_rate_limited_probe_keeps_the_token_and_retries_only_the_probe()
    {
        var start = await StartAsync();
        var id = start.AttemptId!.Value;
        _server.OnJson(CheckPath(start), MisskeyTestJson.CheckOk(token: Token, userId: OwnId, username: OwnName));
        _server.Enqueue(ListPath, FakeHttpAnswer.WithStatus(
            HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "30" }));
        _server.Enqueue(ListPath, FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));

        var limited = await PollAsync(id, 5);
        limited!.State.ShouldBe(MisskeyAuthorisationState.RateLimited);
        limited.RetryAfterSeconds.ShouldBe(30);
        _store.Get(id, Now.AddSeconds(5))!.ProtectedToken.ShouldNotBeNull();

        (await PollAsync(id, 20))!.State.ShouldBe(MisskeyAuthorisationState.Pending);
        _server.RequestsFor(ListPath).Count.ShouldBe(1);

        (await PollAsync(id, 35))!.Authorised.ShouldBeNull();
        var found = await PollAsync(id, 40);

        found!.Authorised.ShouldNotBeNull();
        _server.RequestsFor(CheckPath(start)).Count.ShouldBe(1);
        _server.RequestsFor(ListPath).Count.ShouldBe(3);
    }

    [Test]
    public async Task A_403_probe_is_missing_permission_and_terminal()
    {
        var start = await StartAsync();
        var id = start.AttemptId!.Value;
        _server.OnJson(CheckPath(start), MisskeyTestJson.CheckOk(token: Token, userId: OwnId, username: OwnName));
        _server.On(ListPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.Forbidden));

        var outcome = await PollAsync(id, 5);

        outcome!.State.ShouldBe(MisskeyAuthorisationState.MissingPermission);
        outcome.Authorised.ShouldBeNull();
        (await PollAsync(id, 10)).ShouldBeNull();
    }

    [Test]
    public async Task A_401_probe_is_failed_and_terminal()
    {
        var start = await StartAsync();
        var id = start.AttemptId!.Value;
        _server.OnJson(CheckPath(start), MisskeyTestJson.CheckOk(token: Token, userId: OwnId, username: OwnName));
        _server.On(ListPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.Unauthorized));

        (await PollAsync(id, 5))!.State.ShouldBe(MisskeyAuthorisationState.Failed);
        (await PollAsync(id, 10)).ShouldBeNull();
    }

    [Test]
    public async Task An_unavailable_probe_until_the_deadline_is_failed()
    {
        var start = await StartAsync();
        var id = start.AttemptId!.Value;
        _server.OnJson(CheckPath(start), MisskeyTestJson.CheckOk(token: Token, userId: OwnId, username: OwnName));
        _server.On(ListPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));

        (await PollAsync(id, 5))!.State.ShouldBe(MisskeyAuthorisationState.Pending);
        (await PollAsync(id, 10))!.State.ShouldBe(MisskeyAuthorisationState.Pending);

        (await PollAsync(id, AfterDeadline))!.State.ShouldBe(MisskeyAuthorisationState.Failed);
        _server.RequestsFor(CheckPath(start)).Count.ShouldBe(1);
    }

    [Test]
    public async Task A_cancelled_poll_never_loses_a_token_the_server_handed_out()
    {
        var start = await StartAsync();
        var id = start.AttemptId!.Value;
        _server.OnJson(CheckPath(start), MisskeyTestJson.CheckOk(token: Token, userId: OwnId, username: OwnName));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => _service.PollAsync(id, Now.AddSeconds(5), cancelled.Token));

        _server.RequestsFor(CheckPath(start)).Count.ShouldBe(1);
        _store.Get(id, Now.AddSeconds(5))!.ProtectedToken.ShouldNotBeNull();
        var outcome = await PollAsync(id, 10);
        outcome!.Authorised.ShouldNotBeNull();
        _protector.Unprotect(outcome.Authorised.ProtectedToken).ShouldBe(Token);
        _server.RequestsFor(CheckPath(start)).Count.ShouldBe(1);
    }

    [Test]
    public async Task A_second_poll_while_one_runs_answers_pending_without_reaching_the_server()
    {
        var gate = new GateHandler(_server, ListPath);
        _service = CreateService(gate);
        var start = await StartAsync();
        var id = start.AttemptId!.Value;
        _server.OnJson(CheckPath(start), MisskeyTestJson.CheckOk(token: Token, userId: OwnId, username: OwnName));

        var first = Task.Run(() => PollAsync(id, 5));
        await gate.WaitUntilHeldAsync(1);
        var second = await PollAsync(id, 30);
        gate.Release();

        second!.State.ShouldBe(MisskeyAuthorisationState.Pending);
        second.Authorised.ShouldBeNull();
        (await first)!.Authorised.ShouldNotBeNull();
        _server.RequestsFor(CheckPath(start)).Count.ShouldBe(1);
        _server.RequestsFor(ListPath).Count.ShouldBe(1);
    }

    [Test]
    public async Task Cancel_removes_the_attempt()
    {
        var start = await StartAsync();
        var id = start.AttemptId!.Value;

        _service.Cancel(id);

        (await PollAsync(id, 5)).ShouldBeNull();
        _service.Complete(id).ShouldBeFalse();
        _server.RequestsFor(CheckPath(start)).ShouldBeEmpty();
        _service.Cancel(Guid.NewGuid());
        Enumerable.Range(0, 3).ShouldAllBe(_ => _store.TryReserve(Now));
    }

    [Test]
    public async Task Log_lines_carry_no_host_session_token_or_user()
    {
        var failing = await StartAsync();
        _server.On(CheckPath(failing), _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));
        await PollAsync(failing.AttemptId!.Value, 5);
        await PollAsync(failing.AttemptId!.Value, AfterDeadline);

        var probed = await StartAsync();
        _server.OnJson(CheckPath(probed), MisskeyTestJson.CheckOk(token: Token, userId: OwnId, username: OwnName));
        _server.On(ListPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.Forbidden));
        await PollAsync(probed.AttemptId!.Value, 5);

        var created = await StartAsync();
        _server.OnJson(CheckPath(created), MisskeyTestJson.CheckOk(token: Token, userId: OwnId, username: OwnName));
        _server.OnJson(ListPath, MisskeyTestJson.List());
        await PollAsync(created.AttemptId!.Value, 5);

        _server.OnJson(MetaPath, MisskeyTestJson.Meta(uri: "https://other.example"));
        await StartAsync();
        _server.OnJson(MetaPath, MisskeyTestJson.Meta(version: "13.0.0"));
        await StartAsync();

        var logged = string.Join("\n", _logs.AllText);
        _logs.Entries.ShouldNotBeEmpty();
        foreach (var hidden in new[] { Host, Token, OwnId, OwnName, ServerName, "other.example", SessionOf(failing), SessionOf(probed), SessionOf(created) })
        {
            logged.ShouldNotContain(hidden);
        }
    }

    private static string SessionOf(MisskeyAuthorisationStart start) => new Uri(start.AuthorizeUrl!).Segments[^1];

    private static string CheckPath(MisskeyAuthorisationStart start) => "api/miauth/" + SessionOf(start) + "/check";

    private static IEnumerable<string> StringValuesOf(object instance) =>
        instance.GetType()
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Select(field => field.GetValue(instance))
            .OfType<string>();

    private Task<MisskeyAuthorisationStart> StartAsync() => _service.StartAsync(Host, Options, null, CancellationToken.None);

    private Task<MisskeyPollOutcome?> PollAsync(Guid id, int seconds) =>
        _service.PollAsync(id, Now.AddSeconds(seconds), CancellationToken.None);

    private MisskeyAuthorisationService CreateService(HttpMessageHandler? inner = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ =>
        {
            var guard = new ReadOnlyRequestGuardHandler(MisskeyApiPaths.AllowList, MisskeyApiPaths.NoQueryKeys)
            {
                InnerHandler = inner ?? _server,
            };
            var http = new HttpClient(guard, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, MisskeyApiConstants.ClientOptions);
            return http;
        });
        var client = new MisskeyApiClient(factory, MisskeyApiConstants.ClientOptions, new CapturingLogger<MisskeyApiClient>(_logs));
        return new MisskeyAuthorisationService(
            client, _store, new MisskeyTokenProbe(client), _protector, new FixedClock(Now),
            new CapturingLogger<MisskeyAuthorisationService>(_logs));
    }
}
