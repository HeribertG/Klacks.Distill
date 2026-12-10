// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Reads and writes what a mailbox says about the read state of its mails. Every write is one UPDATE of <c>message_note</c> that
/// sets only <c>source_read_state</c>, <c>source_read_utc</c> and <c>source_checked_utc</c>, in one statement so that the check
/// constraint (read time present exactly for read, gone and deleted) always holds, and only on rows whose state changes: an unchanged note
/// is never written, so a pass never collides with the owner's "mark all shown done" on notes whose state did not move. The
/// owner's columns (<c>done_utc</c>, <c>kept_open_utc</c>) are never written here. References are read for their account, external
/// id, receive time and Message-ID only; nothing here selects rows for a model. The check candidates are ordered without the
/// note-state rule: only gone notes come last (their message left the folder), everything else newest received first. A note deleted
/// in its source is no candidate and is not set back to unknown on a new UID validity: its deletion was found by Message-ID. The answered
/// flag is written the same way (only on rows whose flag changes) and is kept on a new UID validity: it is a fact about the mail.
/// The same two writes store what a Telegram or Slack account says (feature F37); its check candidates are listed by account and
/// receive time only (a chat external id has no UID validity).
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class MailReadStateRepository(DistillDbContext context) : IMailReadStateRepository
{
    private const int PresentSourceStatesFirst = 0;
    private const int GoneSourceStatesLast = 1;

    public async Task<IReadOnlyList<MailReadStateCandidate>> ListCheckCandidatesAsync(
        Guid accountId, long uidValidity, DateTime receivedSinceUtc, DateTime nowUtc, int take, CancellationToken cancellationToken)
    {
        var prefix = ExternalMessageId.PrefixOf(uidValidity);
        return await context.MessageNotes
            .Where(NoteExpiry.NotExpiredAt(nowUtc))
            .Where(note => note.DoneUtc == null && note.SourceReadState != SourceReadState.Deleted)
            .Join(
                context.MessageRefs,
                note => note.MessageRefId,
                reference => reference.Id,
                (note, reference) => new
                {
                    note.SourceReadState, reference.SourceAccountId, reference.ExternalId, reference.ReceivedUtc, reference.InternetMessageId,
                })
            .Where(row => row.SourceAccountId == accountId && row.ReceivedUtc >= receivedSinceUtc && row.ExternalId.StartsWith(prefix))
            .OrderBy(row => row.SourceReadState == SourceReadState.Gone ? GoneSourceStatesLast : PresentSourceStatesFirst)
            .ThenByDescending(row => row.ReceivedUtc)
            .ThenBy(row => row.ExternalId)
            .Take(take)
            .Select(row => new MailReadStateCandidate(row.ExternalId, row.SourceReadState, row.InternetMessageId))
            .ToListAsync(cancellationToken);
    }

    public async Task<int> SaveReadStateAsync(
        Guid accountId, IReadOnlyList<string> externalIds, SourceReadState state, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (state == SourceReadState.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown is written only when the UID validity changed.");
        }

        if (externalIds.Count == 0)
        {
            return 0;
        }

        var ids = externalIds.ToArray();
        DateTime? readUtc = state == SourceReadState.Unread ? null : nowUtc;
        var references = context.MessageRefs
            .Where(reference => reference.SourceAccountId == accountId && ids.Contains(reference.ExternalId))
            .Select(reference => reference.Id);
        return await context.MessageNotes
            .Where(note => references.Contains(note.MessageRefId) && note.SourceReadState != state)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(note => note.SourceReadState, state)
                    .SetProperty(note => note.SourceReadUtc, readUtc)
                    .SetProperty(note => note.SourceCheckedUtc, nowUtc),
                cancellationToken);
    }

    public async Task<int> SaveAnsweredAsync(
        Guid accountId, IReadOnlyList<string> externalIds, bool answered, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (externalIds.Count == 0)
        {
            return 0;
        }

        var ids = externalIds.ToArray();
        var references = context.MessageRefs
            .Where(reference => reference.SourceAccountId == accountId && ids.Contains(reference.ExternalId))
            .Select(reference => reference.Id);
        return await context.MessageNotes
            .Where(note => references.Contains(note.MessageRefId) && note.SourceAnswered != answered)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(note => note.SourceAnswered, answered)
                    .SetProperty(note => note.SourceCheckedUtc, nowUtc),
                cancellationToken);
    }

    public async Task<MailRecheckTarget?> FindRecheckTargetAsync(
        Guid messageRefId, DateTime? hideExpiredAtUtc, CancellationToken cancellationToken)
    {
        var notes = context.MessageNotes.AsNoTracking().Where(note => note.MessageRefId == messageRefId);
        if (hideExpiredAtUtc is { } atUtc)
        {
            notes = notes.Where(NoteExpiry.NotExpiredAt(atUtc));
        }

        return await notes
            .Join(
                context.MessageRefs.AsNoTracking(),
                note => note.MessageRefId,
                reference => reference.Id,
                (note, reference) => new MailRecheckTarget(
                    reference.SourceAccountId,
                    new MailReadStateCandidate(reference.ExternalId, note.SourceReadState, reference.InternetMessageId),
                    note.DoneUtc != null))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ChatReadStateCandidate>> ListChatCheckCandidatesAsync(
        Guid accountId, DateTime receivedSinceUtc, DateTime nowUtc, int take, CancellationToken cancellationToken) =>
        await context.MessageNotes
            .AsNoTracking()
            .Where(NoteExpiry.NotExpiredAt(nowUtc))
            .Where(note => note.DoneUtc == null)
            .Join(
                context.MessageRefs.AsNoTracking(),
                note => note.MessageRefId,
                reference => reference.Id,
                (note, reference) => new
                {
                    note.SourceAnswered, reference.SourceAccountId, reference.ExternalId, reference.ReceivedUtc, reference.ChatContext,
                    reference.ChatThreadTs,
                })
            .Where(row => row.SourceAccountId == accountId && row.ReceivedUtc >= receivedSinceUtc)
            .OrderByDescending(row => row.ReceivedUtc)
            .ThenBy(row => row.ExternalId)
            .Take(take)
            .Select(row => new ChatReadStateCandidate(row.ExternalId, row.ChatContext, row.ChatThreadTs, row.SourceAnswered))
            .ToListAsync(cancellationToken);

    public async Task<ChatRecheckTarget?> FindChatRecheckTargetAsync(
        Guid messageRefId, DateTime? hideExpiredAtUtc, CancellationToken cancellationToken)
    {
        var notes = context.MessageNotes.AsNoTracking().Where(note => note.MessageRefId == messageRefId);
        if (hideExpiredAtUtc is { } atUtc)
        {
            notes = notes.Where(NoteExpiry.NotExpiredAt(atUtc));
        }

        return await notes
            .Join(
                context.MessageRefs.AsNoTracking(),
                note => note.MessageRefId,
                reference => reference.Id,
                (note, reference) => new ChatRecheckTarget(
                    reference.SourceAccountId,
                    new ChatReadStateCandidate(reference.ExternalId, reference.ChatContext, reference.ChatThreadTs, note.SourceAnswered),
                    note.DoneUtc != null))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<int> ForgetOtherUidValidityAsync(Guid accountId, long uidValidity, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var prefix = ExternalMessageId.PrefixOf(uidValidity);
        var references = context.MessageRefs
            .Where(reference => reference.SourceAccountId == accountId && !reference.ExternalId.StartsWith(prefix))
            .Select(reference => reference.Id);
        return await context.MessageNotes
            .Where(note => references.Contains(note.MessageRefId)
                && note.SourceReadState != SourceReadState.Unknown
                && note.SourceReadState != SourceReadState.Deleted)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(note => note.SourceReadState, SourceReadState.Unknown)
                    .SetProperty(note => note.SourceReadUtc, (DateTime?)null)
                    .SetProperty(note => note.SourceCheckedUtc, nowUtc),
                cancellationToken);
    }
}
