// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;
using static Klacks.Distill.Tests.Integration.MastodonPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The 90-day rule for a Mastodon account: a notification at or before the retention floor is never taken (both sides of the boundary
/// are asserted), the purge removes a Mastodon reference whose message is older than the floor and keeps a newer one, and a
/// notification the instance delivers again after the purge is not noted again.
/// </summary>
[TestFixture]
public class MastodonRetentionTests
{
    private static readonly DateTime Floor = Start.AddDays(-PipelineDefaults.NoteRetentionDays);

    private MastodonPipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new MastodonPipelineRig();
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task A_notification_older_than_the_floor_is_not_taken()
    {
        await _rig.SeedAccountAsync(connectedUtc: Start.AddDays(-PipelineDefaults.NoteRetentionDays - 10));
        _rig.Server.Add(Note(1, created: Floor.AddSeconds(-1)), Note(2, created: Floor), Note(3, created: Floor.AddSeconds(1)));

        await _rig.RunAsync();

        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([ExternalId(3)]);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task The_purge_removes_a_mastodon_reference_older_than_the_floor_and_keeps_a_newer_one()
    {
        await _rig.SeedAccountAsync();
        await PurgeSeed.AddWaitingRefAsync(
            AccountId, ExternalId(1), ProcessingState.Pending, Start.AddDays(-1), ChatContext.Mention, MessagePlatform.Mastodon, receivedUtc: Floor);
        await PurgeSeed.AddWaitingRefAsync(
            AccountId, ExternalId(2), ProcessingState.Pending, Start.AddDays(-1), ChatContext.Mention, MessagePlatform.Mastodon,
            receivedUtc: Floor.AddSeconds(1));
        await using (var context = TestDatabase.CreateContext())
        {
            var due = await new MessagePurgeRepository(context).ListWaitingOlderThanAsync(Floor, 10, CancellationToken.None);
            due.Select(candidate => candidate.ExternalId).ShouldBe([ExternalId(1)]);
            due.Single().AccountKind.ShouldBe(SourceKind.Mastodon);
        }

        await PurgeAsync();

        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([ExternalId(2)]);
    }

    [Test]
    public async Task A_stored_mastodon_reference_delivered_again_after_the_purge_is_not_noted_again()
    {
        await _rig.SeedAccountAsync();
        _rig.Server.Add(Note(1, created: Start.AddMinutes(-30)));
        await _rig.RunAsync();
        (await RefsAsync()).Count.ShouldBe(1);
        await using (var before = TestDatabase.CreateContext())
        {
            (await before.MessageNotes.CountAsync()).ShouldBe(1);
        }

        _rig.Clock.UtcNow = Start.AddDays(PipelineDefaults.NoteRetentionDays + 1);
        await PurgeAsync();
        (await RefsAsync()).ShouldBeEmpty();
        await using (var lost = TestDatabase.CreateContext())
        {
            await lost.Database.ExecuteSqlRawAsync("DELETE FROM chat_cursor");
        }

        var requestsBefore = _rig.Server.ListRequests.Count;
        await _rig.RunAsync();

        _rig.Server.ListRequests.Count.ShouldBeGreaterThan(requestsBefore);
        (await RefsAsync()).ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(0);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    private async Task PurgeAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await new NotePurgeService(
            new MessagePurgeRepository(context), _rig.Clock, Options.Create(new DistillOptions { NotePurgeEnabled = true }),
            NullLogger<NotePurgeService>.Instance, batchPause: TimeSpan.Zero).PurgeAsync(CancellationToken.None);
    }
}
