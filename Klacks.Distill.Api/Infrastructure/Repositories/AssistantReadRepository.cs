// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Reads message data for the assistant model, and only data the model may see: every query starts from references that are not
/// excluded from AI (<c>AiEligible()</c>) and from accounts whose effective mode is Distill now, so notes of an account switched to
/// notify-only drop out at once. A gist that is a preview of the original message is cut in the database and never read, and a
/// search never matches it. While the retention purge is on, a note whose 90 days are over is left out like in the owner's list, also
/// before the purge has deleted it. A subject is cut to <see cref="AssistantDefaults.MaxSubjectChars"/>. Nothing selected here carries
/// an external id, a message id, a link or a credential. The reusable note join of the owner's own list is not used.
/// The masking dictionary is read elsewhere (<see cref="IAssistantDictionarySource"/>), never through this class.
/// </summary>
/// <param name="context">Database context of the current scope</param>
/// <param name="options">Tells whether the retention purge is on, which decides whether an expired note is hidden</param>
/// <param name="timeProvider">Names the time at which a note counts as expired</param>
public sealed class AssistantReadRepository(DistillDbContext context, IOptions<DistillOptions> options, TimeProvider timeProvider)
    : IAssistantReadRepository
{
    public async Task<IReadOnlyList<AssistantNoteItem>> ListNotesAsync(AssistantNoteQuery query, CancellationToken cancellationToken) =>
        await ReadNotesAsync(Filtered(EligibleNotes(), query), query, cancellationToken);

    public async Task<IReadOnlyList<AssistantNoteItem>> SearchNotesAsync(
        string words, AssistantNoteQuery query, CancellationToken cancellationToken) =>
        Matching(words, query) is { } rows ? await ReadNotesAsync(rows, query, cancellationToken) : [];

    public async Task<int> CountNotesAsync(AssistantNoteQuery query, CancellationToken cancellationToken) =>
        await Filtered(EligibleNotes(), query).CountAsync(cancellationToken);

    public async Task<int> CountSearchMatchesAsync(string words, AssistantNoteQuery query, CancellationToken cancellationToken) =>
        Matching(words, query) is { } rows ? await rows.CountAsync(cancellationToken) : 0;

    public async Task<AssistantNoteItem?> FindNoteAsync(Guid id, CancellationToken cancellationToken)
    {
        var items = await ReadNotesAsync(
            EligibleNotes().Where(row => row.Message.Id == id), new AssistantNoteQuery { State = NoteStateFilter.All, Take = 1 },
            cancellationToken);
        return items.FirstOrDefault();
    }

    public async Task<IReadOnlyList<Guid>> ListNoteIdsWithFactAsync(
        IReadOnlyCollection<Guid> ids, NoteFact fact, CancellationToken cancellationToken)
    {
        var rows = EligibleNotes().Where(row => ids.Contains(row.Message.Id));
        rows = fact switch
        {
            NoteFact.Done => rows.Where(row => row.Note.DoneUtc != null),
            NoteFact.KeptOpen => rows.Where(row => row.Note.KeptOpenUtc != null),
            _ => throw new ArgumentOutOfRangeException(nameof(fact), fact, null),
        };
        return await rows.Select(row => row.Message.Id).Distinct().ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AssistantFailedItem>> ListFailedAsync(int take, CancellationToken cancellationToken)
    {
        var rows = await (from message in EligibleMessages()
                          join account in EligibleAccounts() on message.SourceAccountId equals account.Id
                          where message.State == ProcessingState.Failed
                          orderby message.ReceivedUtc descending, message.Id
                          select new
                          {
                              message.Id, message.ReceivedUtc, message.Platform, AccountName = account.DisplayName, message.SenderName,
                              message.SenderAddress, message.Subject, message.FailureReason, message.Attempts,
                          })
            .Take(Clamp(take))
            .ToListAsync(cancellationToken);
        return rows.Select(row => new AssistantFailedItem(
                row.Id, row.ReceivedUtc, row.Platform, row.AccountName, row.SenderName, row.SenderAddress, ShortenSubject(row.Subject),
                row.FailureReason, row.Attempts))
            .ToList();
    }

    public async Task<IReadOnlyList<AssistantBulkItem>> ListBulkAsync(int take, CancellationToken cancellationToken)
    {
        var rows = await (from message in EligibleMessages()
                          join account in EligibleAccounts() on message.SourceAccountId equals account.Id
                          where message.State == ProcessingState.Bulk
                          orderby message.ReceivedUtc descending, message.Id
                          select new
                          {
                              message.Id, message.ReceivedUtc, message.Platform, AccountName = account.DisplayName, message.SenderName,
                              message.SenderAddress, message.Subject, message.BulkPreChecked, message.BulkPromoted,
                          })
            .Take(Clamp(take))
            .ToListAsync(cancellationToken);
        return rows.Select(row => new AssistantBulkItem(
                row.Id, row.ReceivedUtc, row.Platform, row.AccountName, row.SenderName, row.SenderAddress, ShortenSubject(row.Subject),
                row.BulkPreChecked, row.BulkPromoted))
            .ToList();
    }

    public async Task<int> CountFailedAsync(CancellationToken cancellationToken) =>
        await (from message in EligibleMessages()
               join account in EligibleAccounts() on message.SourceAccountId equals account.Id
               where message.State == ProcessingState.Failed
               select message.Id)
            .CountAsync(cancellationToken);

    public async Task<int> CountBulkAsync(CancellationToken cancellationToken) =>
        await (from message in EligibleMessages()
               join account in EligibleAccounts() on message.SourceAccountId equals account.Id
               where message.State == ProcessingState.Bulk
               select message.Id)
            .CountAsync(cancellationToken);

    public Task<AssistantNoteCounts> CountNotesByStateAsync(CancellationToken cancellationToken) =>
        CountNotesByStateAsync(new AssistantNoteQuery { State = NoteStateFilter.All }, cancellationToken);

    public async Task<AssistantNoteCounts> CountNotesByStateAsync(AssistantNoteQuery filters, CancellationToken cancellationToken)
    {
        var rows = Filtered(EligibleNotes(), filters with { State = NoteStateFilter.All });
        var open = await AssistantNoteStatePredicates.InState(rows, NoteStateFilter.Open).CountAsync(cancellationToken);
        var steppedBack = await AssistantNoteStatePredicates.InState(rows, NoteStateFilter.SteppedBack).CountAsync(cancellationToken);
        var done = await AssistantNoteStatePredicates.InState(rows, NoteStateFilter.Done).CountAsync(cancellationToken);
        return new AssistantNoteCounts(open, steppedBack, done);
    }

    private IQueryable<MessageRef> EligibleMessages() => context.MessageRefs.AiEligible().AsNoTracking();

    private IQueryable<SourceAccount> EligibleAccounts() => context.SourceAccounts.AsNoTracking().InDistillMode();

    private IQueryable<MessageNote> LiveNotes()
    {
        var notes = context.MessageNotes.AsNoTracking();
        return options.Value.NotePurgeEnabled ? notes.Where(NoteExpiry.NotExpiredAt(timeProvider.GetUtcNow().UtcDateTime)) : notes;
    }

    private IQueryable<AssistantNoteRow> EligibleNotes() =>
        from note in LiveNotes()
        join message in EligibleMessages() on note.MessageRefId equals message.Id
        join account in EligibleAccounts() on message.SourceAccountId equals account.Id
        select new AssistantNoteRow { Note = note, Message = message, Account = account };

    private IQueryable<AssistantNoteRow>? Matching(string words, AssistantNoteQuery query)
    {
        var terms = SearchTerms.Split(words).Take(SearchLimits.MaxTerms).Select(Shorten).ToList();
        if (terms.Count == 0)
        {
            return null;
        }

        var rows = Filtered(EligibleNotes(), query);
        foreach (var term in terms)
        {
            var pattern = LikePattern.Contains(term);
            rows = rows.Where(row =>
                EF.Functions.ILike(row.Note.Topic, pattern, LikePattern.EscapeCharacter)
                || (AssistantGistRule.ReleasedKinds.Contains(row.Note.GistKind)
                    && EF.Functions.ILike(row.Note.Gist, pattern, LikePattern.EscapeCharacter))
                || EF.Functions.ILike(row.Note.ExpectedAction!, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.Message.SenderName, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.Message.Subject, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.Account.DisplayName, pattern, LikePattern.EscapeCharacter));
        }

        return rows;
    }

    private static IQueryable<AssistantNoteRow> Filtered(IQueryable<AssistantNoteRow> rows, AssistantNoteQuery query)
    {
        rows = AssistantNoteStatePredicates.InState(rows, query.State);
        if (query.MinImportance is { } minImportance)
        {
            rows = rows.Where(row => row.Note.Importance >= minImportance);
        }

        if (query.Kind is { } kind)
        {
            rows = rows.Where(row => row.Note.Kind == kind);
        }

        if (query.AccountId is { } accountId)
        {
            rows = rows.Where(row => row.Account.Id == accountId);
        }

        if (query.HasDeadline is { } hasDeadline)
        {
            rows = hasDeadline ? rows.Where(row => row.Note.Deadline != null) : rows.Where(row => row.Note.Deadline == null);
        }

        if (query.DeadlineFrom is { } deadlineFrom)
        {
            rows = rows.Where(row => row.Note.Deadline != null && row.Note.Deadline >= deadlineFrom);
        }

        if (query.DeadlineBefore is { } deadlineBefore)
        {
            rows = rows.Where(row => row.Note.Deadline != null && row.Note.Deadline < deadlineBefore);
        }

        if (query.ReceivedSinceUtc is { } since)
        {
            rows = rows.Where(row => row.Message.ReceivedUtc >= since);
        }

        if (query.ReceivedBeforeUtc is { } before)
        {
            rows = rows.Where(row => row.Message.ReceivedUtc < before);
        }

        return rows;
    }

    private static async Task<IReadOnlyList<AssistantNoteItem>> ReadNotesAsync(
        IQueryable<AssistantNoteRow> rows, AssistantNoteQuery query, CancellationToken cancellationToken)
    {
        var ordered = query.Sort == NoteSort.Received
            ? rows.OrderByDescending(row => row.Message.ReceivedUtc).ThenBy(row => row.Message.Id)
            : rows.OrderByDescending(row => row.Note.Importance).ThenByDescending(row => row.Message.ReceivedUtc).ThenBy(row => row.Message.Id);

        var page = await ordered
            .Take(Clamp(query.Take))
            .Select(row => new
            {
                row.Message.Id,
                row.Message.ReceivedUtc,
                row.Message.Platform,
                AccountName = row.Account.DisplayName,
                row.Message.SenderName,
                row.Message.SenderAddress,
                row.Message.Subject,
                row.Note.Topic,
                Gist = AssistantGistRule.ReleasedKinds.Contains(row.Note.GistKind) ? row.Note.Gist : null,
                GistWithheld = !AssistantGistRule.ReleasedKinds.Contains(row.Note.GistKind),
                row.Note.ExpectedAction,
                row.Note.Deadline,
                row.Note.Importance,
                row.Note.Kind,
                row.Note.Reason,
                ServiceKey = row.Message.ServiceAuthenticity == ServiceAuthenticity.Verified ? row.Message.ServiceKey : null,
                Facts = new NoteStateFacts(
                    row.Note.DoneUtc, row.Note.KeptOpenUtc, row.Note.SourceReadState, row.Account.StepBackWhenRead,
                    row.Note.ExpectedAction, row.Note.Deadline, row.Note.SourceAnswered, row.Account.StepBackWhenAnswered),
            })
            .ToListAsync(cancellationToken);

        return page.Select(row => new AssistantNoteItem(
                row.Id, row.ReceivedUtc, row.Platform, row.AccountName, row.SenderName, row.SenderAddress, ShortenSubject(row.Subject),
                row.Topic, row.Gist, row.GistWithheld, row.ExpectedAction, row.Deadline, row.Importance, row.Kind, row.Reason,
                NoteStateRule.Evaluate(row.Facts).State, row.ServiceKey))
            .ToList();
    }

    private static int Clamp(int take) => Math.Clamp(take, 1, AssistantDefaults.MaxListItems);

    private static string ShortenSubject(string subject) =>
        subject.Length <= AssistantDefaults.MaxSubjectChars ? subject : subject[..AssistantDefaults.MaxSubjectChars];

    private static string Shorten(string term) =>
        term.Length <= SearchLimits.MaxLength ? term : term[..SearchLimits.MaxLength];
}
