// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using static Klacks.Distill.Tests.Integration.DiscourseApiRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The whole device authorisation through the real application: the real routes, handlers, authorisation service, store and clients
/// against an in-memory forum that encrypts a real key with the public key the application posted. A start answers the user code and
/// the activation link, the poll is paced by the forum's interval (a movable clock, no sleeping), an authorised attempt creates
/// exactly one account, a denied or expired attempt ends, and a renewal replaces the key of the stored account only, keeping its
/// references, notes and cursor.
/// </summary>
[TestFixture]
public class DiscourseAuthorisationFlowTests
{
    private const string Forum = FakeDiscourseServer.DefaultHost;
    private const string DisplayName = "My forum";
    private const string OldSecret = "old-protected-secret-marker";
    private const string StatePending = "pending";
    private const string StateCreated = "created";
    private const string StateRenewed = "renewed";
    private const string StateDenied = "denied";
    private const string StateExpired = "expired";
    private const string PendingStatus = "authorization_pending";
    private const string AuthorizedStatus = "authorized";
    private const string DeniedStatus = "access_denied";
    private const int IntervalSeconds = 5;
    private const int LifetimeSeconds = 600;

    private DiscourseApiRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = await CreateAsync();
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task Start_poll_pending_then_authorized_creates_one_account()
    {
        var started = await StartedAsync(new { forum = Forum, displayName = DisplayName, processingMode = "NotifyOnly", notifyPreviewEnabled = false });

        started.GetProperty("userCode").GetString().ShouldBe(FakeDiscourseAuthorisationHandler.UserCode);
        started.GetProperty("activationUrl").GetString().ShouldBe(
            $"https://{Forum}/user-api-key/activate?request={FakeDiscourseAuthorisationHandler.RequestToken}");
        started.GetProperty("expiresInSeconds").GetInt32().ShouldBe(LifetimeSeconds);
        started.GetProperty("pollIntervalSeconds").GetInt32().ShouldBe(IntervalSeconds);
        var attemptId = started.GetProperty("authorisationId").GetGuid();

        (await StateOfAsync(attemptId)).ShouldBe(StatePending);
        _rig.Server.Authorisation.PollRequests.ShouldBeEmpty();
        _rig.Advance(IntervalSeconds);
        (await StateOfAsync(attemptId)).ShouldBe(StatePending);
        _rig.Server.Authorisation.PollRequests.Count.ShouldBe(1);
        (await StateOfAsync(attemptId)).ShouldBe(StatePending);
        _rig.Server.Authorisation.PollRequests.Count.ShouldBe(1);

        _rig.Server.Authorisation.PollStatus = AuthorizedStatus;
        _rig.Advance(IntervalSeconds);
        var created = await PollAsync(attemptId);

        created.GetProperty("state").GetString().ShouldBe(StateCreated);
        created.GetProperty("forum").GetString().ShouldBe(Forum);
        created.GetProperty("userName").GetString().ShouldBe(FakeDiscourseServer.OwnerName);
        var accountId = created.GetProperty("accountId").GetGuid();
        await using var check = TestDatabase.CreateContext();
        var account = await check.SourceAccounts.AsNoTracking().SingleAsync();
        account.Id.ShouldBe(accountId);
        account.Kind.ShouldBe(SourceKind.Discourse);
        account.AuthKind.ShouldBe(SourceAuthKind.DiscourseUserApiKey);
        account.Host.ShouldBe(Forum);
        account.DisplayName.ShouldBe(DisplayName);
        account.UserName.ShouldBe(FakeDiscourseServer.OwnerName);
        account.ExternalUserId.ShouldBe(FakeDiscourseServer.OwnerId);
        account.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        account.NotifyPreviewEnabled.ShouldBeFalse();
        account.ExternalTeamId.ShouldBe(PostedClientId());
        account.ProtectedSecret.ShouldNotBe(FakeDiscourseAuthorisationHandler.Key);
        _rig.Services.GetRequiredService<ISecretProtector>().Unprotect(account.ProtectedSecret).ShouldBe(FakeDiscourseAuthorisationHandler.Key);
        (await _rig.PollAsync(attemptId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _rig.Server.Violations.ShouldBeEmpty();
    }

    [Test]
    public async Task Denied_and_expired_end_the_attempt()
    {
        var denied = (await StartedAsync(new { forum = Forum })).GetProperty("authorisationId").GetGuid();
        _rig.Server.Authorisation.PollStatus = DeniedStatus;
        _rig.Advance(IntervalSeconds);

        (await StateOfAsync(denied)).ShouldBe(StateDenied);
        (await _rig.PollAsync(denied)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        _rig.Server.Authorisation.PollStatus = PendingStatus;
        var expired = (await StartedAsync(new { forum = Forum })).GetProperty("authorisationId").GetGuid();
        _rig.Advance(LifetimeSeconds + 1);

        (await StateOfAsync(expired)).ShouldBe(StateExpired);
        (await _rig.PollAsync(expired)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
        _rig.Server.Violations.ShouldBeEmpty();
    }

    [Test]
    public async Task A_renewal_keeps_references_notes_and_cursor()
    {
        using (var seed = new DiscoursePipelineRig())
        {
            await seed.SeedAccountAsync(SourceProcessingMode.NotifyOnly, previewEnabled: false);
            seed.AddMentions(1, 2);
            await seed.RunAsync();
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await context.SourceAccounts.ExecuteUpdateAsync(setters => setters
                .SetProperty(account => account.ProtectedSecret, OldSecret)
                .SetProperty(account => account.NeedsSignIn, true));
        }

        var referencesBefore = await DiscoursePipelineRig.RefsAsync();
        var cursorsBefore = await DiscoursePipelineRig.CursorsAsync();
        await using (var before = TestDatabase.CreateContext())
        {
            (await before.MessageNotes.CountAsync()).ShouldBe(2);
        }

        var response = await _rig.RenewAsync(DiscoursePipelineRig.AccountId);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var attemptId = (await BodyOfAsync(response)).GetProperty("authorisationId").GetGuid();
        PostedClientId().ShouldBe(DiscoursePipelineRig.ClientId);
        _rig.Server.Authorisation.PollStatus = AuthorizedStatus;
        _rig.Advance(IntervalSeconds);

        var renewed = await PollAsync(attemptId);

        renewed.GetProperty("state").GetString().ShouldBe(StateRenewed);
        renewed.GetProperty("accountId").GetGuid().ShouldBe(DiscoursePipelineRig.AccountId);
        var account = await DiscoursePipelineRig.ReadAccountAsync();
        account.NeedsSignIn.ShouldBeFalse();
        account.ProtectedSecret.ShouldNotBe(OldSecret);
        account.ExternalTeamId.ShouldBe(DiscoursePipelineRig.ClientId);
        _rig.Services.GetRequiredService<ISecretProtector>().Unprotect(account.ProtectedSecret).ShouldBe(FakeDiscourseAuthorisationHandler.Key);
        (await DiscoursePipelineRig.RefsAsync()).Select(reference => reference.Id).ShouldBe(referencesBefore.Select(reference => reference.Id));
        (await DiscoursePipelineRig.CursorsAsync()).Select(cursor => (cursor.Id, cursor.LastTs))
            .ShouldBe(cursorsBefore.Select(cursor => (cursor.Id, cursor.LastTs)));
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(2);
        (await check.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task The_fake_server_saw_no_user_api_key_header_on_the_authorisation_routes_and_no_post_on_the_read_routes()
    {
        var attemptId = (await StartedAsync(new { forum = Forum })).GetProperty("authorisationId").GetGuid();
        _rig.Server.Authorisation.PollStatus = AuthorizedStatus;
        _rig.Advance(IntervalSeconds);
        (await StateOfAsync(attemptId)).ShouldBe(StateCreated);

        var authorisation = _rig.Server.Authorisation.Http.Requests;
        authorisation.Count.ShouldBe(4);
        authorisation.ShouldAllBe(request => !request.Headers.ContainsKey(FakeDiscourseServer.KeyHeader)
            && !request.Headers.ContainsKey(FakeDiscourseServer.ClientIdHeader) && request.Uri.Host == Forum);
        authorisation.Select(request => (request.HttpMethod, request.Path)).ShouldBe(
        [
            (HttpMethod.Get, FakeDiscourseAuthorisationHandler.InfoPath),
            (HttpMethod.Head, FakeDiscourseAuthorisationHandler.ProbePath),
            (HttpMethod.Post, FakeDiscourseAuthorisationHandler.DevicePath),
            (HttpMethod.Post, FakeDiscourseAuthorisationHandler.PollPath),
        ]);
        var reads = _rig.Server.Forum().Handler.Requests;
        reads.Select(request => request.Path).ShouldBe([FakeDiscourseServer.MePath]);
        reads.ShouldAllBe(request => request.HttpMethod == HttpMethod.Get
            && request.Headers[FakeDiscourseServer.KeyHeader] == FakeDiscourseAuthorisationHandler.Key);
        _rig.Server.Violations.ShouldBeEmpty();
    }

    private string PostedClientId() =>
        JsonDocument.Parse(_rig.Server.Authorisation.Http.RequestsFor(FakeDiscourseAuthorisationHandler.DevicePath).Single().Body)
            .RootElement.GetProperty("client_id").GetString()!;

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
