// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The tab counts and "mark all shown done" leave out a note whose 90 days are over at the list time exactly when asked to, so the
/// digest the counts give is the digest the bulk checks; a note the purge deletes between the counts and the click makes the list
/// changed.
/// </summary>
[TestFixture]
public class NoteStateExpiryTests
{
    private const int ExpiredAgeDays = 91;
    private const int YoungAgeDays = 10;

    private static readonly DateTime ListedAt = new(2027, 3, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime DoneAt = ListedAt.AddMinutes(5);

    private Guid _expired;
    private Guid _young;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        var accountId = await NoteStateSeed.AccountAsync();
        _expired = await NoteStateSeed.NoteAsync(accountId, "Expired", ListedAt.AddDays(-ExpiredAgeDays));
        _young = await NoteStateSeed.NoteAsync(accountId, "Young", ListedAt.AddDays(-YoungAgeDays));
    }

    [Test]
    public async Task The_counts_leave_out_a_note_expired_at_the_list_time_only_when_asked()
    {
        var all = await CountAsync(hideExpired: false);
        var hiding = await CountAsync(hideExpired: true);
        await RemoveAsync(_expired);
        var onlyTheYoungNote = await CountAsync(hideExpired: false);

        all.Open.ShouldBe(2);
        hiding.Open.ShouldBe(1);
        hiding.OpenDigest.ShouldNotBe(all.OpenDigest);
        hiding.OpenDigest.ShouldBe(onlyTheYoungNote.OpenDigest);
        onlyTheYoungNote.Open.ShouldBe(1);
    }

    [Test]
    public async Task Mark_all_shown_done_with_the_digest_of_hiding_counts_marks_only_the_young_note()
    {
        var counts = await CountAsync(hideExpired: true);

        var outcome = await MarkAsync(counts, hideExpired: true);

        outcome.ShouldBe(new MarkShownNotesDoneOutcome(MarkShownNotesDoneResult.Marked, 1));
        (await DoneUtcAsync(_young)).ShouldBe(DoneAt);
        (await DoneUtcAsync(_expired)).ShouldBeNull();
    }

    [Test]
    public async Task Mark_all_shown_done_without_hiding_refuses_the_digest_of_hiding_counts()
    {
        var counts = await CountAsync(hideExpired: true);

        var outcome = await MarkAsync(counts, hideExpired: false);

        outcome.ShouldBe(new MarkShownNotesDoneOutcome(MarkShownNotesDoneResult.CountChanged, 0));
        (await DoneUtcAsync(_young)).ShouldBeNull();
    }

    [Test]
    public async Task A_note_purged_between_the_counts_and_the_click_makes_the_list_changed()
    {
        await RemoveAsync(_expired);
        var accountId = await NoteStateSeed.AccountAsync();
        var second = await NoteStateSeed.NoteAsync(accountId, "Second young", ListedAt.AddDays(-YoungAgeDays));
        var counts = await CountAsync(hideExpired: true);
        await RemoveAsync(second);

        var outcome = await MarkAsync(counts, hideExpired: true);

        outcome.ShouldBe(new MarkShownNotesDoneOutcome(MarkShownNotesDoneResult.CountChanged, 0));
        (await DoneUtcAsync(_young)).ShouldBeNull();
    }

    private static async Task<NoteStateCounts> CountAsync(bool hideExpired)
    {
        await using var context = TestDatabase.CreateContext();
        return await new NoteStateRepository(context).CountByStateAsync(new NoteSelection(), ListedAt, CancellationToken.None, hideExpired);
    }

    private static async Task<MarkShownNotesDoneOutcome> MarkAsync(NoteStateCounts counts, bool hideExpired)
    {
        await using var context = TestDatabase.CreateContext();
        return await new NoteStateRepository(context).MarkShownDoneAsync(
            new NoteSelection(), NoteStateFilter.Open, counts.Open, counts.OpenDigest, ListedAt, DoneAt, CancellationToken.None, hideExpired);
    }

    private static async Task RemoveAsync(Guid messageRefId)
    {
        await using var context = TestDatabase.CreateContext();
        await new MessagePurgeRepository(context).ApplyAsync([messageRefId], [], [], CancellationToken.None);
    }

    private static async Task<DateTime?> DoneUtcAsync(Guid messageRefId)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageNotes.AsNoTracking().Where(note => note.MessageRefId == messageRefId)
            .Select(note => note.DoneUtc).SingleAsync();
    }
}
