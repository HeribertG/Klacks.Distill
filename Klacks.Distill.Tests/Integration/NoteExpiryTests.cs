// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// "Expired" means one thing for the purge and for the note join of the UI: the two predicates split the notes exactly at the
/// boundary, and the list hides a note from the second its days are over, only when it is asked to.
/// </summary>
[TestFixture]
public class NoteExpiryTests
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(PipelineDefaults.NoteRetentionDays);
    private static readonly DateTime Now = PurgeSeed.Written.AddDays(90);
    private static readonly Guid Account = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await PurgeSeed.AddMailAccountAsync(Account, 7, 1000);
    }

    [Test]
    public async Task Expired_and_not_expired_split_the_notes_exactly_at_the_boundary()
    {
        await PurgeSeed.AddNoteAsync(Account, "7:1", Now.AddSeconds(-1) - Retention);
        await PurgeSeed.AddNoteAsync(Account, "7:2", Now - Retention);
        await PurgeSeed.AddNoteAsync(Account, "7:3", Now.AddSeconds(1) - Retention);
        await using var context = TestDatabase.CreateContext();

        var expired = await context.MessageNotes.Where(NoteExpiry.ExpiredAt(Now)).Select(note => note.Id).ToListAsync();
        var alive = await NoteRowQuery.NotExpiredAt(NoteRowQuery.All(context), Now).Select(row => row.Note.Id).ToListAsync();

        expired.Count.ShouldBe(2);
        alive.Count.ShouldBe(1);
        expired.Intersect(alive).ShouldBeEmpty();
        (expired.Count + alive.Count).ShouldBe(await context.MessageNotes.CountAsync());
    }

    [Test]
    public async Task The_list_hides_a_note_from_the_second_its_days_are_over_and_only_when_asked()
    {
        await PurgeSeed.AddNoteAsync(Account, "7:1", PurgeSeed.Written);
        var expiry = PurgeSeed.Written + Retention;
        await using var context = TestDatabase.CreateContext();
        var repository = new MessageRepository(context);
        var filter = new NoteListFilter { State = NoteStateFilter.All };

        (await repository.ListNotesAsync(filter, CancellationToken.None, expiry.AddSeconds(-1))).Items.Count.ShouldBe(1);
        var atExpiry = await repository.ListNotesAsync(filter, CancellationToken.None, expiry);
        var notAsked = await repository.ListNotesAsync(filter, CancellationToken.None);

        atExpiry.Items.ShouldBeEmpty();
        atExpiry.TotalCount.ShouldBe(0);
        notAsked.Items.Count.ShouldBe(1);
        notAsked.TotalCount.ShouldBe(1);
    }
}
