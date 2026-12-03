// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using Shouldly;
using static Klacks.Distill.Tests.Integration.MisskeyApiRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The whole MiAuth authorisation through the real application: the real routes, handlers, authorisation service, store, client and
/// guard against an in-memory server that hands its token out once. A start answers the consent address built from the host, a
/// session and constants, the poll is paced by five seconds (a movable clock, no sleeping), an approved attempt creates exactly one
/// account, an unanswered attempt expires, and a renewal replaces the token of the stored account only, keeping its references, notes
/// and cursors. The server records every request it saw and refuses every shape outside the six routes.
/// </summary>
[TestFixture]
public class MisskeyAuthorisationFlowTests
{
    private const string Server = StrictMisskeyServer.DefaultHost;
    private const string DisplayName = "My server";
    private const string OldSecret = "old-protected-secret-marker";
    private const string StatePending = "pending";
    private const string StateCreated = "created";
    private const string StateRenewed = "renewed";
    private const string StateExpired = "expired";
    private const string CheckRoute = "/check";
    private const int IntervalSeconds = 5;
    private const int LifetimeSeconds = 600;

    private MisskeyApiRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = await CreateAsync();
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task Start_poll_pending_then_ok_creates_one_account()
    {
        var started = await StartedAsync(new { server = Server, displayName = DisplayName, processingMode = "NotifyOnly", notifyPreviewEnabled = false });

        var url = new Uri(started.GetProperty("authorizeUrl").GetString()!);
        url.Host.ShouldBe(Server);
        url.AbsolutePath.ShouldStartWith("/miauth/");
        QueryHelpers.ParseQuery(url.Query)["permission"].ToString().ShouldBe("read:notifications,read:chat");
        started.GetProperty("expiresInSeconds").GetInt32().ShouldBe(LifetimeSeconds);
        started.GetProperty("pollIntervalSeconds").GetInt32().ShouldBe(IntervalSeconds);
        var attemptId = started.GetProperty("authorisationId").GetGuid();

        (await StateOfAsync(attemptId)).ShouldBe(StatePending);
        CheckRequests().ShouldBeEmpty();
        _rig.Advance(IntervalSeconds);
        (await StateOfAsync(attemptId)).ShouldBe(StatePending);
        CheckRequests().Count.ShouldBe(1);
        (await StateOfAsync(attemptId)).ShouldBe(StatePending);
        CheckRequests().Count.ShouldBe(1);

        _rig.Server.Host().Approved = true;
        _rig.Advance(IntervalSeconds);
        var created = await PollAsync(attemptId);

        created.GetProperty("state").GetString().ShouldBe(StateCreated);
        created.GetProperty("server").GetString().ShouldBe(Server);
        created.GetProperty("userName").GetString().ShouldBe(FakeMisskeyHost.OwnName);
        var accountId = created.GetProperty("accountId").GetGuid();
        await using var check = TestDatabase.CreateContext();
        var account = await check.SourceAccounts.AsNoTracking().SingleAsync();
        account.Id.ShouldBe(accountId);
        account.Kind.ShouldBe(SourceKind.Misskey);
        account.AuthKind.ShouldBe(SourceAuthKind.MisskeyToken);
        account.Host.ShouldBe(Server);
        account.DisplayName.ShouldBe(DisplayName);
        account.UserName.ShouldBe(FakeMisskeyHost.OwnName);
        account.ExternalUserId.ShouldBe(MisskeyPipelineRig.OwnId);
        account.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        account.NotifyPreviewEnabled.ShouldBeFalse();
        account.ProtectedSecret.ShouldNotBe(FakeMisskeyHost.DefaultToken);
        _rig.Services.GetRequiredService<ISecretProtector>().Unprotect(account.ProtectedSecret).ShouldBe(FakeMisskeyHost.DefaultToken);
        (await _rig.PollAsync(attemptId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _rig.Server.Violations.ShouldBeEmpty();
    }

    [Test]
    public async Task An_unanswered_attempt_expires()
    {
        var attemptId = (await StartedAsync(new { server = Server })).GetProperty("authorisationId").GetGuid();
        _rig.Advance(IntervalSeconds);
        (await StateOfAsync(attemptId)).ShouldBe(StatePending);
        _rig.Advance(LifetimeSeconds - IntervalSeconds + 1);

        (await StateOfAsync(attemptId)).ShouldBe(StateExpired);

        (await _rig.PollAsync(attemptId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
        _rig.Server.Violations.ShouldBeEmpty();
    }

    [Test]
    public async Task A_renewal_keeps_references_notes_and_cursors()
    {
        using (var seed = new MisskeyPipelineRig())
        {
            await seed.SeedAccountAsync(SourceProcessingMode.NotifyOnly, previewEnabled: false);
            seed.AddMentions(1, 2);
            seed.AddChat(1);
            await seed.RunAsync();
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await context.SourceAccounts.ExecuteUpdateAsync(setters => setters
                .SetProperty(account => account.ProtectedSecret, OldSecret)
                .SetProperty(account => account.NeedsSignIn, true));
        }

        var referencesBefore = await MisskeyPipelineRig.RefsAsync();
        var cursorsBefore = await MisskeyPipelineRig.CursorsAsync();
        referencesBefore.Count.ShouldBe(3);
        cursorsBefore.Count.ShouldBe(2);
        await using (var before = TestDatabase.CreateContext())
        {
            (await before.MessageNotes.CountAsync()).ShouldBe(3);
        }

        var response = await _rig.RenewAsync(MisskeyPipelineRig.AccountId);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var attemptId = (await BodyOfAsync(response)).GetProperty("authorisationId").GetGuid();
        _rig.Server.Host().Approved = true;
        _rig.Advance(IntervalSeconds);

        var renewed = await PollAsync(attemptId);

        renewed.GetProperty("state").GetString().ShouldBe(StateRenewed);
        renewed.GetProperty("accountId").GetGuid().ShouldBe(MisskeyPipelineRig.AccountId);
        var account = await MisskeyPipelineRig.ReadAccountAsync();
        account.NeedsSignIn.ShouldBeFalse();
        account.ProtectedSecret.ShouldNotBe(OldSecret);
        _rig.Services.GetRequiredService<ISecretProtector>().Unprotect(account.ProtectedSecret).ShouldBe(FakeMisskeyHost.DefaultToken);
        (await MisskeyPipelineRig.RefsAsync()).Select(reference => reference.Id).ShouldBe(referencesBefore.Select(reference => reference.Id));
        (await MisskeyPipelineRig.CursorsAsync()).Select(cursor => (cursor.Id, cursor.ConversationId, cursor.LastTs))
            .ShouldBe(cursorsBefore.Select(cursor => (cursor.Id, cursor.ConversationId, cursor.LastTs)));
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(3);
        (await check.SourceAccounts.CountAsync()).ShouldBe(1);
        _rig.Server.Violations.ShouldBeEmpty();
    }

    [Test]
    public async Task The_fake_server_saw_no_authorization_on_meta_or_check_and_never_a_token_in_a_body()
    {
        var attemptId = (await StartedAsync(new { server = Server })).GetProperty("authorisationId").GetGuid();
        _rig.Server.Host().Approved = true;
        _rig.Advance(IntervalSeconds);
        (await StateOfAsync(attemptId)).ShouldBe(StateCreated);

        var requests = _rig.Server.Requests;
        requests.Select(request => request.Path).First().ShouldBe(FakeMisskeyHost.MetaPath);
        requests.ShouldAllBe(request => request.HttpMethod == HttpMethod.Post && request.Uri.Host == Server && request.Uri.Query.Length == 0);
        var tokenless = requests.Where(request => request.Path == FakeMisskeyHost.MetaPath || request.Path.EndsWith(CheckRoute, StringComparison.Ordinal)).ToList();
        tokenless.Count.ShouldBe(2);
        tokenless.ShouldAllBe(request => request.AuthorizationScheme == null && !request.Headers.ContainsKey("Authorization"));
        tokenless.Single(request => request.Path == FakeMisskeyHost.MetaPath).Body.ShouldBe("{\"detail\":false}");
        tokenless.Single(request => request.Path != FakeMisskeyHost.MetaPath).Body.ShouldBeEmpty();
        var reads = requests.Except(tokenless).ToList();
        reads.Select(request => request.Path).ShouldBe([FakeMisskeyServer.ListPath]);
        reads.ShouldAllBe(request => request.AuthorizationScheme == StrictMisskeyServer.BearerScheme
            && request.AuthorizationParameter == FakeMisskeyHost.DefaultToken && request.Body.Contains("\"markAsRead\":false", StringComparison.Ordinal));
        requests.ShouldAllBe(request => !request.Body.Contains(FakeMisskeyHost.DefaultToken, StringComparison.Ordinal));
        _rig.Server.Violations.ShouldBeEmpty();
    }

    private IReadOnlyList<FakeHttpRequest> CheckRequests() =>
        _rig.Server.Requests.Where(request => request.Path.EndsWith(CheckRoute, StringComparison.Ordinal)).ToList();

    private async Task<JsonElement> StartedAsync(object body)
    {
        var response = await _rig.StartAsync(body);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await BodyOfAsync(response);
    }

    private async Task<JsonElement> PollAsync(Guid attemptId)
    {
        var response = await _rig.PollAsync(attemptId);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await BodyOfAsync(response);
    }

    private async Task<string?> StateOfAsync(Guid attemptId) => (await PollAsync(attemptId)).GetProperty("state").GetString();
}
