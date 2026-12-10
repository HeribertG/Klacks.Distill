// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// One pass over one chat account (Slack, Telegram, Mastodon, Hacker News or Discourse; design section 6.1): resolve the token; right before the read, take the account's mode, preview
/// switch, bot switch and enabled flag again (<see cref="MessageProcessor.RefreshAsync"/>; an account removed or disabled by then is
/// not read); read with the effective mode (a reader that reads the account again under its own lock, the Telegram reader, reports the mode it
/// really used, which can only be stricter: <see cref="ChatFetchResult.ReadMode"/>; the references of a read as a preview are flagged
/// excluded from AI by that mode, never by the mode the pass started with), the stored cursors (untracked
/// copies), the external ids stored in the search window and the external ids excluded from AI (kept out of every context); capture every returned message and notify or distill it with the shared
/// rules (a blocked LLM only counts the message as waiting: chat positions do not wait, decision D22); store the cursors only after
/// the references, so a pass that ends early (an exception or a cancellation) keeps the stored cursors in front of everything it did
/// not finish. Before the first read of an account, its backlog boundary (<see cref="ChatBacklog"/>, taken from the moment the account
/// was connected) is written in a write of its own, once, so no crash, time limit or refused token can move it; a backlog still open
/// <see cref="SlackDefaults.BacklogOpenDays"/> after its boundary is closed by time in a write of its own before the read; while the backlog is open, the stored external ids handed to the reader
/// reach back to the window before that boundary; after the cursors are stored, a read that walked the whole backlog window closes the
/// backlog for good. A new reference of a backlog message is counted in the same transaction that stores it. Before each message the account's mode, preview switch, bot switch and enabled flag are read again (<see cref="MessageProcessor.RefreshAsync"/>);
/// an account removed or disabled meanwhile stops here without an error and without writing cursors or state; so does one removed or
/// disabled during the read itself, which is checked again after the messages and before the cursors are written (also when the read
/// returned nothing: a removed account has no row the cursors could belong to, and a disabled one keeps its stored error). The stored
/// external ids handed to the reader are chosen by received time, which is kind-neutral: a stored message older than that window that is
/// delivered again is found by its external id and gets no second reference or note. Then at most 20 waiting
/// chat messages are taken again, oldest first, not those handled in this pass and none received at or before the retention floor
/// (<see cref="RetentionFloor"/>: such a reference gets no note, is left unchanged for the purge and takes no slot), each decided with the account's fresh values before
/// any model is involved: a flagged one, or any while the account is NotifyOnly, gets the template note without a call to the source
/// and without a preview (decision D12); only the others are fetched again, only while the source is usable
/// (<see cref="ChatReadErrors.LeavesSourceUsable"/>, one rule for every chat reader) and an LLM call is
/// possible, distilled, or marked failed without an attempt when gone. A waiting message that cannot be read again for a reason of its
/// own (not a rate limit, not a refused token) uses one attempt (after the last it is failed and listed as such) and the re-read goes on
/// with the next one; a rate limit or the time limit ends the model part of the re-read. Finally the last sync time and the last error are written. A
/// refused token marks the account as needing a new sign-in (conditional on the secret the pass started with, or on the secret the
/// reader reports it ended with when it read the secret itself, like a revoked Microsoft sign-in) and stores nothing else; <c>SignInRequired</c> is written as the last error only when that flag was really set, so a renewal
/// that landed meanwhile leaves no stale error. The pass makes no call to the source of its own: everything goes through the reader. Log lines
/// carry the account id and kinds only. The read state and the answered flag of the stored notes of a Telegram or Slack account
/// (feature F37) are asked in the same read (<see cref="ChatReadStatePass"/>: listed before the read while one of the account's
/// step-back switches is on, stored after the cursors; never failing the pass, and nothing stored when the source refused the token).
/// </summary>
/// <param name="accounts">Sync state and the "needs a new token" flag</param>
/// <param name="messages">References and stored external ids</param>
/// <param name="cursors">Chat cursors of the account</param>
/// <param name="reader">Reads the chat source</param>
/// <param name="credentials">Produces the token</param>
/// <param name="processor">The shared per-message rules</param>
/// <param name="clock">UTC now</param>
/// <param name="timeProvider">Measures the time limit of the account's reading (<see cref="SlackDefaults.AccountReadTimeLimit"/>, a
/// Slack-named constant that bounds Slack, Telegram, Mastodon, Hacker News and Discourse accounts alike; for a Telegram account it includes the wait for the
/// session lock; a Mastodon account that runs out of it shows <see cref="SourceAccountErrors.MastodonTimeLimit"/>, see
/// <see cref="ChatReadErrors.TimeLimitFor"/>):
/// only the time spent inside reader calls counts (each call gets what is left of the limit); when it runs out, the reader stops like
/// at a rate limit and keeps what it read; model calls run on the pass's own token and do not count</param>
/// <param name="logger">The pipeline's logger</param>
/// <param name="readStatePass">Lists the notes whose read state the read asks for and stores the answers; null asks nothing</param>
internal sealed class ChatAccountPass(
    ISourceAccountRepository accounts,
    IMessageRepository messages,
    IChatCursorRepository cursors,
    IChatSourceReader reader,
    IMailboxCredentialResolver credentials,
    MessageProcessor processor,
    IDistillClock clock,
    TimeProvider timeProvider,
    ILogger logger,
    ChatReadStatePass? readStatePass = null)
{
    internal Task ProcessAsync(SourceAccount account, ConfiguredLlm? llm, PipelineCounters counters, CancellationToken cancellationToken) =>
        ProcessAsync(account, llm, counters, new ReadBudget(timeProvider), cancellationToken);

    private async Task ProcessAsync(
        SourceAccount account, ConfiguredLlm? llm, PipelineCounters counters, ReadBudget budget, CancellationToken cancellationToken)
    {
        var resolution = await credentials.ResolveAsync(account, cancellationToken);
        if (resolution.Credential is not { } credential)
        {
            logger.LogWarning("Source account {AccountId} was not read: {CredentialStatus}", account.Id, resolution.Status);
            await SaveStateAsync(account, CredentialErrors.For(resolution.Status), cancellationToken);
            return;
        }

        await FixBacklogBoundaryAsync(account, cancellationToken);
        await CloseExpiredBacklogAsync(account, cancellationToken);
        var storedCursors = await cursors.ListAsync(account.Id, cancellationToken);
        var known = await messages.ListExternalIdsSinceAsync(account.Id, KnownSince(account), cancellationToken);
        var aiExcluded = await messages.ListAiExcludedExternalIdsAsync(account.Id, null, cancellationToken);
        var readState = readStatePass is null ? null : await readStatePass.PrepareAsync(account, cancellationToken);
        if (!await processor.RefreshAsync(account, cancellationToken))
        {
            LogStopped(account);
            return;
        }

        var mode = SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode);
        var (fetch, _) = await budget.ReadAsync(
            token => reader.FetchNewAsync(account, credential, mode, storedCursors, known, aiExcluded, token, readState), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var usedSecret = fetch.UsedProtectedSecret ?? account.ProtectedSecret;
        if (fetch.SignInRequired)
        {
            if (await MarkNeedsNewTokenAsync(account, usedSecret, cancellationToken))
            {
                await SaveStateAsync(account, SourceAccountErrors.SignInRequired, cancellationToken);
            }

            return;
        }

        var readMode = fetch.ReadMode ?? mode;
        var handled = new List<string>(fetch.Messages.Count);
        foreach (var message in fetch.Messages)
        {
            counters.Fetched++;
            if (await processor.ProcessMessageAsync(account, message, llm, counters, readMode, cancellationToken) == MessageStep.AccountStopped)
            {
                LogStopped(account);
                return;
            }

            handled.Add(message.ExternalId);
        }

        if (!await processor.RefreshAsync(account, cancellationToken))
        {
            LogStopped(account);
            return;
        }

        await cursors.ReplaceAsync(account.Id, fetch.Cursors, cancellationToken);
        if (readStatePass is not null)
        {
            await readStatePass.RecordAsync(account.Id, fetch.ReadStates, cancellationToken);
        }

        if (fetch.BacklogWalked && ChatBacklog.IsOpen(account, clock.UtcNow))
        {
            await accounts.CloseChatBacklogAsync(account.Id, clock.UtcNow, cancellationToken);
        }

        var sourceUsable = ChatReadErrors.LeavesSourceUsable(fetch.LastError);
        var (rereadError, stopped) = await RereadAsync(
            account, credential, usedSecret, llm, handled, aiExcluded, sourceUsable, counters, budget, cancellationToken);
        if (stopped)
        {
            LogStopped(account);
            return;
        }

        await SaveStateAsync(account, rereadError ?? fetch.LastError, cancellationToken);
    }

    private async Task<(string? Error, bool Stopped)> RereadAsync(
        SourceAccount account, MailboxCredential credential, string usedSecret, ConfiguredLlm? llm, List<string> handled,
        IReadOnlySet<string> aiExcluded, bool sourceUsable, PipelineCounters counters, ReadBudget budget, CancellationToken cancellationToken)
    {
        var floorUtc = RetentionFloor.Of(clock.UtcNow, PipelineDefaults.NoteRetentionDays);
        var waiting = await messages.ListPendingChatAsync(account.Id, handled, floorUtc, RereadLimitOf(account.Kind), cancellationToken);
        var distilling = sourceUsable;
        string? error = null;
        foreach (var messageRef in waiting)
        {
            if (!await processor.RefreshAsync(account, cancellationToken))
            {
                return (null, true);
            }

            if (MessageProcessor.RequiresNotifyOnly(account, messageRef))
            {
                await processor.NotifyAsync(account, messageRef, null, counters, cancellationToken);
                continue;
            }

            if (!distilling)
            {
                continue;
            }

            if (!await processor.CanDistillAsync(llm, counters, cancellationToken))
            {
                distilling = false;
                continue;
            }

            var (stored, timeIsUp) = budget.Exhausted
                ? (new ChatStoredFetch(ChatStoredStatus.Unavailable), true)
                : await budget.ReadAsync(token => reader.FetchStoredAsync(account, credential, messageRef, aiExcluded, token), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (timeIsUp)
            {
                error ??= ChatReadErrors.TimeLimitFor(account.Kind);
                distilling = false;
                continue;
            }

            switch (stored.Status)
            {
                case ChatStoredStatus.Found when stored.Message is { } message:
                    if (!await processor.RefreshAsync(account, cancellationToken))
                    {
                        return (null, true);
                    }

                    if (MessageProcessor.RequiresNotifyOnly(account, messageRef))
                    {
                        await processor.NotifyAsync(account, messageRef, null, counters, cancellationToken);
                    }
                    else if (!await processor.DistillStoredChatAsync(account, messageRef, message, llm!, counters, cancellationToken))
                    {
                        distilling = false;
                    }

                    break;
                case ChatStoredStatus.Gone:
                    await processor.MarkChatGoneAsync(messageRef, counters, cancellationToken);
                    break;
                case ChatStoredStatus.Failed:
                    logger.LogWarning("Waiting chat message {MessageRefId} could not be read again", messageRef.Id);
                    await processor.RegisterFailedAttemptAsync(messageRef, counters, cancellationToken);
                    break;
                case ChatStoredStatus.SignInRequired:
                    if (await MarkNeedsNewTokenAsync(account, usedSecret, cancellationToken))
                    {
                        error = SourceAccountErrors.SignInRequired;
                    }

                    distilling = false;
                    break;
                default:
                    distilling = false;
                    break;
            }
        }

        return (error, false);
    }

    private static int RereadLimitOf(SourceKind kind) =>
        kind == SourceKind.Telegram ? TelegramDefaults.MaxRereadsPerPass : SlackDefaults.MaxRereadsPerPass;

    private sealed class ReadBudget(TimeProvider timeProvider)
    {
        private TimeSpan _used = TimeSpan.Zero;

        internal bool Exhausted => _used >= SlackDefaults.AccountReadTimeLimit;

        internal async Task<(T Result, bool TimeIsUp)> ReadAsync<T>(Func<CancellationToken, Task<T>> read, CancellationToken cancellationToken)
        {
            using var limit = new CancellationTokenSource(SlackDefaults.AccountReadTimeLimit - _used, timeProvider);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
            var started = timeProvider.GetUtcNow();
            try
            {
                var result = await read(linked.Token);
                return (result, limit.IsCancellationRequested);
            }
            finally
            {
                _used += timeProvider.GetUtcNow() - started;
            }
        }
    }

    private async Task FixBacklogBoundaryAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (account.ChatBacklogBoundaryUtc is not null)
        {
            return;
        }

        var boundary = ChatBacklog.BoundaryFor(account.CreatedUtc);
        await accounts.SaveChatBacklogBoundaryAsync(account.Id, boundary, cancellationToken);
        account.ChatBacklogBoundaryUtc = boundary;
    }

    private DateTime KnownSince(SourceAccount account)
    {
        var lookBack = TimeSpan.FromDays(SlackDefaults.InitialBackfillDays + SlackDefaults.SearchOverlapDays);
        var since = clock.UtcNow - lookBack;
        var backlogSince = ChatBacklog.BoundaryOf(account, clock.UtcNow) - lookBack;
        return ChatBacklog.IsOpen(account, clock.UtcNow) && backlogSince < since ? backlogSince : since;
    }

    private async Task CloseExpiredBacklogAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (account.ChatBacklogClosedUtc is not null || !ChatBacklog.HasExpired(account, clock.UtcNow))
        {
            return;
        }

        var closedUtc = clock.UtcNow;
        await accounts.CloseChatBacklogAsync(account.Id, closedUtc, cancellationToken);
        account.ChatBacklogClosedUtc = closedUtc;
    }

    private void LogStopped(SourceAccount account) =>
        logger.LogInformation("Source account {AccountId} was removed or disabled during its pass; its handling stopped", account.Id);

    private async Task<bool> MarkNeedsNewTokenAsync(SourceAccount account, string usedSecret, CancellationToken cancellationToken)
    {
        if (!await accounts.MarkNeedsSignInAsync(account.Id, usedSecret, cancellationToken))
        {
            return false;
        }

        logger.LogWarning("Source account {AccountId} needs a new token", account.Id);
        return true;
    }

    private Task SaveStateAsync(SourceAccount account, string? error, CancellationToken cancellationToken) =>
        accounts.SaveSyncStateAsync(account.Id, account.UidValidity, account.LastSeenUid, error, clock.UtcNow, cancellationToken);
}
