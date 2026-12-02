// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;
using static Klacks.Distill.Tests.Integration.HackerNewsPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The 90-day rule for a Hacker News account: a reply at or before the retention floor is never taken (both sides of the boundary are
/// asserted), and the purge removes a Hacker News reference whose message is older than the floor and keeps a newer one.
/// </summary>
[TestFixture]
public class HackerNewsRetentionTests
{
    private static readonly DateTime Floor = Start.AddDays(-PipelineDefaults.NoteRetentionDays);

    private HackerNewsPipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new HackerNewsPipelineRig();
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task A_reply_older_than_the_floor_is_not_taken()
    {
        await _rig.SeedAccountAsync(connectedUtc: Start.AddDays(-PipelineDefaults.NoteRetentionDays - 10));
        _rig.AddStory(kids: [ReplyId(1), ReplyId(2), ReplyId(3)]);
        _rig.AddReply(1, created: Floor.AddSeconds(-1));
        _rig.AddReply(2, created: Floor);
        _rig.AddReply(3, created: Floor.AddSeconds(1));

        await _rig.RunAsync();

        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([ExternalId(3)]);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_later_read_does_not_take_a_reply_older_than_the_floor()
    {
        await _rig.SeedAccountAsync();
        _rig.AddStoryWithReplies(1, 1);
        await _rig.RunAsync();
        _rig.AddStory(kids: [ReplyId(1), ReplyId(2), ReplyId(3)]);
        _rig.AddReply(2, created: Floor);
        _rig.AddReply(3, created: Floor.AddSeconds(1));

        await _rig.RunAsync();

        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([ExternalId(1), ExternalId(3)]);
    }

    [Test]
    public async Task The_purge_removes_an_old_hacker_news_reference_and_keeps_a_newer_one()
    {
        await _rig.SeedAccountAsync();
        await PurgeSeed.AddWaitingRefAsync(
            AccountId, ExternalId(1), ProcessingState.Pending, Start.AddDays(-1), ChatContext.Reply, MessagePlatform.HackerNews, receivedUtc: Floor);
        await PurgeSeed.AddWaitingRefAsync(
            AccountId, ExternalId(2), ProcessingState.Pending, Start.AddDays(-1), ChatContext.Reply, MessagePlatform.HackerNews,
            receivedUtc: Floor.AddSeconds(1));
        await using (var context = TestDatabase.CreateContext())
        {
            var due = await new MessagePurgeRepository(context).ListWaitingOlderThanAsync(Floor, 10, CancellationToken.None);
            due.Select(candidate => candidate.ExternalId).ShouldBe([ExternalId(1)]);
            due.Single().AccountKind.ShouldBe(SourceKind.HackerNews);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await new NotePurgeService(
                new MessagePurgeRepository(context), _rig.Clock, Options.Create(new DistillOptions { NotePurgeEnabled = true }),
                NullLogger<NotePurgeService>.Instance, batchPause: TimeSpan.Zero).PurgeAsync(CancellationToken.None);
        }

        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([ExternalId(2)]);
    }
}
