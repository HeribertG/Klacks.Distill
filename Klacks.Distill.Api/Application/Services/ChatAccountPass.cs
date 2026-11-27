// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// One pass over one chat account (design section 6.1): resolve the token; read with the effective mode, the stored cursors (untracked
/// copies), the external ids stored in the search window and the external ids excluded from AI (kept out of every context); capture every returned message and notify or distill it with the shared
/// rules (a blocked LLM only counts the message as waiting: chat positions do not wait, decision D22); store the cursors only after
/// the references, so a pass that ends early (an exception or a cancellation) keeps the stored cursors in front of everything it did
/// not finish. Then at most 20 waiting chat messages are taken again, oldest first, not those handled in this pass, and split before
/// any model is involved: a flagged one, or any while the account is NotifyOnly, gets the template note without a call to the source
/// and without a preview (decision D12); only the others are fetched again, only while the source is usable and an LLM call is
/// possible, distilled, or marked failed without an attempt when gone. Finally the last sync time and the last error are written. A
/// refused token marks the account as needing a new sign-in (conditional on the secret the pass started with, like a revoked Microsoft
/// sign-in) and stores nothing else. The pass makes no call to the source of its own: everything goes through the reader. Log lines
/// carry the account id and kinds only.
/// </summary>
/// <param name="accounts">Sync state and the "needs a new token" flag</param>
/// <param name="messages">References and stored external ids</param>
/// <param name="cursors">Chat cursors of the account</param>
/// <param name="reader">Reads the chat source</param>
/// <param name="credentials">Produces the token</param>
/// <param name="processor">The shared per-message rules</param>
/// <param name="clock">UTC now</param>
/// <param name="logger">The pipeline's logger</param>
internal sealed class ChatAccountPass(
    ISourceAccountRepository accounts,
    IMessageRepository messages,
    IChatCursorRepository cursors,
    IChatSourceReader reader,
    IMailboxCredentialResolver credentials,
    MessageProcessor processor,
    IDistillClock clock,
    ILogger logger)
{
    internal async Task ProcessAsync(SourceAccount account, ConfiguredLlm? llm, PipelineCounters counters, CancellationToken cancellationToken)
    {
        var resolution = await credentials.ResolveAsync(account, cancellationToken);
        if (resolution.Credential is not { } credential)
        {
            logger.LogWarning("Source account {AccountId} was not read: {CredentialStatus}", account.Id, resolution.Status);
            await SaveStateAsync(account, CredentialErrors.For(resolution.Status), cancellationToken);
            return;
        }

        var mode = SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode);
        var storedCursors = await cursors.ListAsync(account.Id, cancellationToken);
        var knownSince = clock.UtcNow.AddDays(-(SlackDefaults.InitialBackfillDays + SlackDefaults.SearchOverlapDays));
        var known = await messages.ListExternalIdsSinceAsync(account.Id, knownSince, cancellationToken);
        var aiExcluded = await messages.ListAiExcludedExternalIdsAsync(account.Id, null, cancellationToken);
        var fetch = await reader.FetchNewAsync(account, credential, mode, storedCursors, known, aiExcluded, cancellationToken);
        if (fetch.SignInRequired)
        {
            await MarkNeedsNewTokenAsync(account, cancellationToken);
            await SaveStateAsync(account, SourceAccountErrors.SignInRequired, cancellationToken);
            return;
        }

        var handled = new List<string>(fetch.Messages.Count);
        foreach (var message in fetch.Messages)
        {
            counters.Fetched++;
            await processor.ProcessMessageAsync(account, message, llm, counters, cancellationToken);
            handled.Add(message.ExternalId);
        }

        await cursors.ReplaceAsync(account.Id, fetch.Cursors, cancellationToken);

        var sourceUsable = fetch.LastError is not (SourceAccountErrors.SlackRateLimited or SourceAccountErrors.SlackUnavailable);
        var lastError = await RereadAsync(account, credential, llm, handled, aiExcluded, sourceUsable, counters, cancellationToken)
            ?? fetch.LastError;
        await SaveStateAsync(account, lastError, cancellationToken);
    }

    private async Task<string?> RereadAsync(
        SourceAccount account, MailboxCredential credential, ConfiguredLlm? llm, List<string> handled, IReadOnlySet<string> aiExcluded,
        bool sourceUsable, PipelineCounters counters, CancellationToken cancellationToken)
    {
        var waiting = await messages.ListPendingChatAsync(account.Id, handled, SlackDefaults.MaxRereadsPerPass, cancellationToken);
        var withoutAi = waiting.Where(messageRef => MessageProcessor.RequiresNotifyOnly(account, messageRef)).ToList();
        foreach (var messageRef in withoutAi)
        {
            await processor.NotifyAsync(account, messageRef, null, counters, cancellationToken);
        }

        if (!sourceUsable)
        {
            return null;
        }

        foreach (var messageRef in waiting.Except(withoutAi))
        {
            if (!await processor.CanDistillAsync(llm, counters, cancellationToken))
            {
                return null;
            }

            var stored = await reader.FetchStoredAsync(account, credential, messageRef, aiExcluded, cancellationToken);
            switch (stored.Status)
            {
                case ChatStoredStatus.Found when stored.Message is { } message:
                    if (!await processor.DistillStoredChatAsync(account, messageRef, message, llm!, counters, cancellationToken))
                    {
                        return null;
                    }

                    break;
                case ChatStoredStatus.Gone:
                    await processor.MarkChatGoneAsync(messageRef, counters, cancellationToken);
                    break;
                case ChatStoredStatus.SignInRequired:
                    await MarkNeedsNewTokenAsync(account, cancellationToken);
                    return SourceAccountErrors.SignInRequired;
                default:
                    return null;
            }
        }

        return null;
    }

    private async Task MarkNeedsNewTokenAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (await accounts.MarkNeedsSignInAsync(account.Id, account.ProtectedSecret, cancellationToken))
        {
            logger.LogWarning("Source account {AccountId} needs a new token", account.Id);
        }
    }

    private Task SaveStateAsync(SourceAccount account, string? error, CancellationToken cancellationToken) =>
        accounts.SaveSyncStateAsync(account.Id, account.UidValidity, account.LastSeenUid, error, clock.UtcNow, cancellationToken);
}
