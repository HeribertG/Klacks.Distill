// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The database keeps the gist kind in step with the AI flag of a note: a note written by a model is always a summary, and a note
/// written without AI is never one.
/// </summary>
[TestFixture]
public class MessageNoteGistKindConstraintTests
{
    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TestCase(false, NoteGistKind.Summary, true)]
    [TestCase(false, NoteGistKind.Preview, false)]
    [TestCase(false, NoteGistKind.Template, false)]
    [TestCase(false, NoteGistKind.ContentLabel, false)]
    [TestCase(true, NoteGistKind.Summary, false)]
    [TestCase(true, NoteGistKind.Preview, true)]
    [TestCase(true, NoteGistKind.Template, true)]
    [TestCase(true, NoteGistKind.ContentLabel, true)]
    public async Task A_note_is_stored_only_when_its_gist_kind_matches_whether_a_model_wrote_it(
        bool withoutAi, NoteGistKind gistKind, bool stored)
    {
        var messageRefId = await SeedRefAsync();
        await using var context = TestDatabase.CreateContext();
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = messageRefId, Topic = "T", Gist = "G", Importance = 3, Kind = NoteKind.Notification,
            Reason = "R", Language = "en", CreatedUtc = Now, ExpiresUtc = Now.AddDays(1), WithoutAi = withoutAi, GistKind = gistKind,
        });

        if (stored)
        {
            await context.SaveChangesAsync();
            await using var check = TestDatabase.CreateContext();
            (await check.MessageNotes.SingleAsync()).GistKind.ShouldBe(gistKind);
        }
        else
        {
            await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
    }

    private static async Task<Guid> SeedRefAsync()
    {
        var accountId = Guid.NewGuid();
        var messageRefId = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = accountId, DisplayName = "A", Host = "imap.test", Port = 993, UseSsl = true, UserName = "u", ProtectedSecret = "x",
            Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
        });
        context.MessageRefs.Add(new MessageRef
        {
            Id = messageRefId, SourceAccountId = accountId, ExternalId = "1:1", SenderName = "S", SenderAddress = "a@b.c", Subject = "Sub",
            ReceivedUtc = Now, State = ProcessingState.Distilled, CreatedUtc = Now,
        });
        await context.SaveChangesAsync();
        return messageRefId;
    }
}
