// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The briefing repository against the guarded test database: only open notes that may reach a model and were written after the mark
/// count, the most important ones are chosen, and the mark only moves forward.
/// </summary>
[TestFixture]
public class BriefingRepositoryTests
{
    private const int HttpsPort = 443;

    private static readonly DateTime Since = NoteStateSeed.Received.AddHours(-1);
    private static readonly DateOnly Today = DateOnly.FromDateTime(NoteStateSeed.Received);

    private Guid _accountId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _accountId = await NoteStateSeed.AccountAsync();
    }

    [Test]
    public async Task Excluded_done_stepped_back_expired_and_older_notes_never_count()
    {
        var open = await NoteStateSeed.NoteAsync(_accountId, "Open", facts: note => note.Briefing = "Anna asks about Friday.");
        await NoteStateSeed.NoteAsync(_accountId, "Done", facts: note => note.DoneUtc = NoteStateSeed.Received);
        await NoteStateSeed.NoteAsync(_accountId, "Read", facts: note =>
        {
            note.SourceReadState = SourceReadState.Read;
            note.SourceReadUtc = NoteStateSeed.Received;
        });
        await NoteStateSeed.NoteAsync(_accountId, "Expired", facts: note => note.ExpiresUtc = NoteStateSeed.Received.AddMinutes(1));
        await NoteStateSeed.NoteAsync(_accountId, "Older", Since.AddMinutes(-1));
        await NoteStateSeed.NoteAsync(_accountId, "At the mark", Since);
        var excluded = await NoteStateSeed.NoteAsync(_accountId, "Excluded");
        await ExcludeFromAiAsync(excluded);

        await using var context = TestDatabase.CreateContext();
        var repository = NewRepository(context);

        (await repository.CountNewNotesAsync(Since, CancellationToken.None)).ShouldBe(1);
        var notes = await repository.ListNewNotesAsync(Since, Today, 7, CancellationToken.None);
        notes.Select(note => note.MessageRefId).ShouldBe([open]);
        notes[0].Briefing.ShouldBe("Anna asks about Friday.");
        notes[0].Topic.ShouldBe("Topic");
        notes[0].SenderName.ShouldBe("Anna");
        notes[0].AccountName.ShouldBe("Mailbox");
        notes[0].SourceAccountId.ShouldBe(_accountId);
    }

    [Test]
    public async Task The_most_important_notes_are_chosen_then_the_newest()
    {
        var low = await NoteStateSeed.NoteAsync(_accountId, "Low", NoteStateSeed.Received.AddMinutes(9), note => note.Importance = 1);
        var high = await NoteStateSeed.NoteAsync(_accountId, "High", NoteStateSeed.Received, note => note.Importance = 5);
        var newer = await NoteStateSeed.NoteAsync(_accountId, "Newer", NoteStateSeed.Received.AddMinutes(5), note => note.Importance = 3);
        await NoteStateSeed.NoteAsync(_accountId, "Older", NoteStateSeed.Received.AddMinutes(1), note => note.Importance = 3);

        await using var context = TestDatabase.CreateContext();
        var notes = await NewRepository(context).ListNewNotesAsync(Since, Today, 2, CancellationToken.None);

        notes.Select(note => note.MessageRefId).ShouldBe([high, newer]);
        notes.Select(note => note.MessageRefId).ShouldNotContain(low);
        (await NewRepository(context).CountNewNotesAsync(Since, CancellationToken.None)).ShouldBe(4);
    }

    [Test]
    public async Task A_note_due_today_is_chosen_before_a_more_important_one_without_a_deadline()
    {
        var due = await NoteStateSeed.NoteAsync(_accountId, "Due", NoteStateSeed.Received, note =>
        {
            note.Importance = 2;
            note.Deadline = Today;
        });
        await NoteStateSeed.NoteAsync(_accountId, "Three", NoteStateSeed.Received.AddMinutes(5), note => note.Importance = 3);

        await using var context = TestDatabase.CreateContext();
        var notes = await NewRepository(context).ListNewNotesAsync(Since, Today, 1, CancellationToken.None);

        notes.Select(note => note.MessageRefId).ShouldBe([due]);
    }

    [Test]
    public async Task A_note_of_an_account_in_notify_only_mode_never_counts()
    {
        var quiet = Guid.NewGuid();
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.SourceAccounts.Add(new SourceAccount
            {
                Id = quiet, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack quiet",
                Host = "example.slack.com", Port = HttpsPort, UseSsl = true, UserName = "berta", ProtectedSecret = "x", IsEnabled = true,
                CreatedUtc = NoteStateSeed.Received, ExternalTeamId = "T0BBBB01", ExternalUserId = "U0BBBB01",
                ProcessingMode = SourceProcessingMode.NotifyOnly,
            });
            await seed.SaveChangesAsync();
        }

        await NoteStateSeed.NoteAsync(quiet, "Quiet");

        await using var context = TestDatabase.CreateContext();
        (await NewRepository(context).CountNewNotesAsync(Since, CancellationToken.None)).ShouldBe(0);
    }

    [Test]
    public async Task With_the_purge_off_an_expired_note_still_counts()
    {
        await NoteStateSeed.NoteAsync(_accountId, "Expired", facts: note => note.ExpiresUtc = NoteStateSeed.Received.AddMinutes(1));

        await using var context = TestDatabase.CreateContext();
        (await NewRepository(context, purgeEnabled: false).CountNewNotesAsync(Since, CancellationToken.None)).ShouldBe(1);
    }

    [Test]
    public async Task The_mark_is_stored_and_never_moves_backwards()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = NewRepository(context);

        (await repository.FindSeenUtcAsync(CancellationToken.None)).ShouldBeNull();
        await repository.MarkSeenAsync(Since, CancellationToken.None);
        (await repository.FindSeenUtcAsync(CancellationToken.None)).ShouldBe(Since);
        await repository.MarkSeenAsync(Since.AddHours(-3), CancellationToken.None);
        (await repository.FindSeenUtcAsync(CancellationToken.None)).ShouldBe(Since);
        await repository.MarkSeenAsync(Since.AddHours(2), CancellationToken.None);
        (await repository.FindSeenUtcAsync(CancellationToken.None)).ShouldBe(Since.AddHours(2));
    }

    private static BriefingRepository NewRepository(DistillDbContext context, bool purgeEnabled = true) => new(
        context, Options.Create(new DistillOptions { NotePurgeEnabled = purgeEnabled }),
        new ManualTimeProvider(new DateTimeOffset(NoteStateSeed.Received.AddHours(1), TimeSpan.Zero)));

    private static async Task ExcludeFromAiAsync(Guid messageRefId)
    {
        await using var context = TestDatabase.CreateContext();
        var reference = await context.MessageRefs.FindAsync(messageRefId);
        reference!.ExcludedFromAi = true;
        await context.SaveChangesAsync();
    }
}
