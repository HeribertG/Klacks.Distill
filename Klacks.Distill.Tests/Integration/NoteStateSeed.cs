// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Seeds mail accounts and notes for the note-state tests. Every note gets its own message reference with a fresh external id; the
/// caller sets the facts. A reference without a note is seeded pending, or as a mail skipped after failed passes (failed, with
/// that reason, as the pipeline stores it). Each call commits in its own context.
/// </summary>
internal static class NoteStateSeed
{
    internal static readonly DateTime Received = new(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);

    private const int NoteLifetimeDays = 90;
    private const int Importance = 3;
    private const int ImapPort = 993;

    internal static async Task<Guid> AccountAsync(bool stepBackWhenRead = true, bool stepBackWhenAnswered = true)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = "Mailbox",
            Host = "imap.example.org", Port = ImapPort, UseSsl = true, UserName = "me", ProtectedSecret = "x", Folder = "INBOX",
            IsEnabled = true, CreatedUtc = Received, StepBackWhenRead = stepBackWhenRead,
            StepBackWhenAnswered = stepBackWhenAnswered,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }

    internal static async Task<Guid> NoteAsync(
        Guid accountId, string subject = "Subject", DateTime? receivedUtc = null, Action<MessageNote>? facts = null)
    {
        var ids = await NotesAsync(accountId, [(subject, receivedUtc ?? Received, facts)]);
        return ids[0];
    }

    internal static async Task<List<Guid>> NotesAsync(
        Guid accountId, IReadOnlyList<(string Subject, DateTime ReceivedUtc, Action<MessageNote>? Facts)> notes)
    {
        await using var context = TestDatabase.CreateContext();
        var ids = new List<Guid>();
        foreach (var (subject, receivedUtc, facts) in notes)
        {
            var reference = NewRef(accountId, subject, receivedUtc, ProcessingState.Distilled);
            var note = new MessageNote
            {
                Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Topic", Gist = "Gist", Importance = Importance,
                Kind = NoteKind.Request, Reason = "Reason", Language = "en", CreatedUtc = receivedUtc,
                ExpiresUtc = receivedUtc.AddDays(NoteLifetimeDays),
            };
            facts?.Invoke(note);
            context.MessageRefs.Add(reference);
            context.MessageNotes.Add(note);
            ids.Add(reference.Id);
        }

        await context.SaveChangesAsync();
        return ids;
    }

    internal static async Task<Guid> RefWithoutNoteAsync(Guid accountId)
    {
        var reference = NewRef(accountId, "Pending", Received, ProcessingState.Pending);
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        await context.SaveChangesAsync();
        return reference.Id;
    }

    internal static async Task<Guid> SkippedMailRefAsync(Guid accountId, string subject = "Skipped")
    {
        var reference = NewRef(accountId, subject, Received, ProcessingState.Failed);
        reference.FailureReason = MessageFailureReason.SkippedAfterFailedPasses;
        reference.Attempts = PipelineDefaults.MaxFailedPassesPerMail;
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        await context.SaveChangesAsync();
        return reference.Id;
    }

    private static MessageRef NewRef(Guid accountId, string subject, DateTime receivedUtc, ProcessingState state) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = Guid.NewGuid().ToString("N"), Platform = MessagePlatform.Mail,
        SenderName = "Anna", SenderAddress = "anna@example.org", Subject = subject, ReceivedUtc = receivedUtc, State = state,
        CreatedUtc = receivedUtc,
    };
}
