// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// One pass over all enabled source accounts: fetch what is new, store a reference, distill, store the
/// note. A message recognised as bulk first gets a relevance pre-check on sender and subject only: when it deserves a full look it
/// takes the normal path, otherwise (or when no pre-check is possible: no usable LLM, budget used up, provider unavailable, no clean
/// answer) it is stored as bulk and the pass goes on, so the pre-check never blocks a mailbox. A promoted bulk message keeps that
/// verdict while it waits, so a later pass neither checks nor counts it again. A message that could not be distilled is not passed, so the next pass fetches it again; after
/// the last attempt it is marked failed. A message the reader could not read gets the same attempt counting, but
/// only once every earlier message of the pass was passed. The default LLM model is resolved once per pass and handed to the
/// distiller for every message, together with the note language; the language and the daily token budget come from the settings, read once per pass. Without a usable model only bulk mail is handled and the other messages wait
/// without using an attempt. When the provider itself fails (an error result or an unreachable endpoint), the message that met the failure
/// is not at fault: it uses no attempt, no further LLM call is made in this pass, bulk mail behind it is still stored, and the other messages
/// are counted as waiting; the mailbox position stays before the first waiting message. A failing account never stops the other accounts.
/// An account whose login credential cannot be produced (stored secret unreadable, Microsoft sign-in needed, not configured or not
/// reachable) is not read and uses no attempt; its last error names the reason and its mailbox position stays. When the mail server
/// refuses an access token, the token is dropped and the account is read exactly once more with a new one; a second refusal is recorded
/// like any other account failure.
/// After all accounts were read, stored bulk mail without a verdict is checked again: at most a fixed number per account, newest first (mail stored in this same pass is left out before the limit),
/// only for accounts read successfully in this pass, and only while an LLM call is possible. The check sees the stored sender and
/// subject only. "Not worth a look" marks the message checked. "Worth a look" is stored as a promotion before anything else happens,
/// then exactly that message is read again, read-only, by its stored UID validity and UID, and distilled like a new one. A promoted
/// stored message keeps its promotion until it becomes a note, is found gone (or belongs to an earlier UID validity: it is then marked
/// checked and the promotion is dropped) or ends failed after the last attempt; later passes read and distill it again without asking
/// the pre-check again and without counting it as re-checked, and only while the provider is up and the budget is not used up. A
/// mailbox that cannot be reached records nothing and leaves the message as it was. A check without a usable answer uses one of
/// a fixed number of check tries (the first sight counts too); after the last one the message is marked checked and given up. A failed
/// distillation or re-read of a promoted stored message uses a normal attempt and ends failed after the last one. This phase never writes
/// the mailbox position or the last error of an account.
/// The distiller and the bulk checker get each message's reference and account and refuse one that may not reach a model
/// (<see cref="AiExcludedMessageException"/>); that is a programming error: it is logged as an error with the reference id only, the
/// message is marked failed at once and never handed to a model again.
/// A mail account (<see cref="SourceAccountKinds.IsMailbox"/>) goes through the mail rules above; a chat account
/// (<see cref="SourceAccountKinds.IsChat"/>: Slack or Telegram) through <see cref="ChatAccountPass"/> with the same per-message rules
/// (<see cref="MessageProcessor"/>); no account is ever handed to the reader of another kind, an account with an unknown pair of kinds
/// is neither resolved nor read (its last error becomes <see cref="SourceAccountErrors.UnsupportedSourceKind"/>), and the stored-bulk re-check covers mail accounts only. Mail accounts are handled before all other
/// accounts (each group in the stored order), so a slow chat source never delays mail; a chat account's reading is bounded by
/// <see cref="SlackDefaults.AccountReadTimeLimit"/>.
/// </summary>
/// <param name="accounts">Source accounts and their sync state</param>
/// <param name="messages">Message references and notes</param>
/// <param name="usage">Daily token counter for the budget</param>
/// <param name="reader">Reads new messages of an account, or one stored message again</param>
/// <param name="chatReader">Reads chat accounts (Slack and Telegram, routed by kind)</param>
/// <param name="cursors">Chat cursors</param>
/// <param name="distiller">Turns one message into a note</param>
/// <param name="bulkChecker">Decides from sender and subject alone whether a bulk message deserves a full look</param>
/// <param name="credentials">Produces the login credential of an account (password or Microsoft access token)</param>
/// <param name="clock">UTC now and the installation's "today"</param>
/// <param name="llmFactory">Resolves the default LLM model once per pass</param>
/// <param name="settings">Daily token budget and note language, read once per pass</param>
/// <param name="logger">Logs failures without message content</param>
/// <param name="timeProvider">Measures the time limit of a chat account's reading; the system clock when not given</param>
public sealed class DistillPipeline(
    ISourceAccountRepository accounts,
    IMessageRepository messages,
    ILlmUsageRepository usage,
    ISourceReader reader,
    IChatSourceReader chatReader,
    IChatCursorRepository cursors,
    IMessageDistiller distiller,
    IBulkRelevanceChecker bulkChecker,
    IMailboxCredentialResolver credentials,
    IDistillClock clock,
    ILlmProviderFactory llmFactory,
    IDistillSettingsProvider settings,
    ILogger<DistillPipeline> logger,
    TimeProvider? timeProvider = null) : IDistillPipeline
{
    private const int MailFirst = 0;
    private const int OthersAfterMail = 1;

    private MessageProcessor? _processor;

    private MessageProcessor Processor =>
        _processor ??= new MessageProcessor(accounts, messages, usage, distiller, bulkChecker, clock, settings, logger);

    private ChatAccountPass? _chatPass;

    private ChatAccountPass ChatPass =>
        _chatPass ??= new ChatAccountPass(
            accounts, messages, cursors, chatReader, credentials, Processor, clock, timeProvider ?? TimeProvider.System, logger);

    public async Task<PipelineRunResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        var counters = new PipelineCounters();
        var llm = await llmFactory.ResolveDefaultAsync(cancellationToken);
        var readAccounts = new List<(SourceAccount Account, long UidValidity)>();

        var enabled = await accounts.ListEnabledAsync(cancellationToken);
        foreach (var account in enabled.OrderBy(account => SourceAccountKinds.IsMailbox(account) ? MailFirst : OthersAfterMail))
        {
            try
            {
                if (SourceAccountKinds.IsMailbox(account))
                {
                    if (await ProcessAccountAsync(account, llm, counters, cancellationToken) is { } uidValidity)
                    {
                        readAccounts.Add((account, uidValidity));
                    }
                }
                else if (SourceAccountKinds.IsChat(account))
                {
                    await ChatPass.ProcessAsync(account, llm, counters, cancellationToken);
                }
                else
                {
                    logger.LogWarning("Source account {AccountId} has a kind no pass reads; it was not read", account.Id);
                    await accounts.SaveSyncStateAsync(
                        account.Id, account.UidValidity, account.LastSeenUid, SourceAccountErrors.UnsupportedSourceKind, clock.UtcNow,
                        cancellationToken);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(
                    "Source account {AccountId} could not be processed ({ExceptionType})", account.Id, exception.GetType().Name);
                messages.DiscardUnsavedChanges();
                await accounts.SaveSyncStateAsync(
                    account.Id, account.UidValidity, account.LastSeenUid, exception.GetType().Name, clock.UtcNow, CancellationToken.None);
            }
        }

        if (llm is not null)
        {
            foreach (var (account, uidValidity) in readAccounts)
            {
                try
                {
                    await RecheckStoredBulkAsync(account, uidValidity, llm, counters, cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    logger.LogWarning(
                        "Stored bulk mail of source account {AccountId} could not be checked again ({ExceptionType})",
                        account.Id, exception.GetType().Name);
                    messages.DiscardUnsavedChanges();
                }
            }
        }

        return counters.ToResult();
    }

    private async Task<long?> ProcessAccountAsync(
        SourceAccount account, ConfiguredLlm? llm, PipelineCounters counters, CancellationToken cancellationToken)
    {
        var fetch = await ReadMailboxAsync(
            account, (credential, token) => reader.FetchNewAsync(account, credential, token), recordCredentialFailure: true, cancellationToken);
        if (fetch is null)
        {
            return null;
        }

        var lastSeen = account.UidValidity == fetch.UidValidity ? account.LastSeenUid : null;

        var allPassed = true;
        var advancing = true;
        foreach (var message in fetch.Messages.OrderBy(message => message.Uid))
        {
            counters.Fetched++;
            var step = await Processor.ProcessMessageAsync(account, message, llm, counters, SourceProcessingMode.Distill, cancellationToken);
            if (step == MessageStep.Blocked)
            {
                allPassed = false;
                break;
            }

            if (step == MessageStep.LlmUnavailable)
            {
                allPassed = false;
                advancing = false;
                continue;
            }

            if (advancing)
            {
                lastSeen = message.Uid;
            }
        }

        if (allPassed
            && fetch.UnreadableUid is { } unreadableUid
            && await ProcessUnreadableAsync(account, fetch.UidValidity, unreadableUid, counters, cancellationToken))
        {
            lastSeen = unreadableUid;
        }

        await accounts.SaveSyncStateAsync(account.Id, fetch.UidValidity, lastSeen, null, clock.UtcNow, cancellationToken);
        return fetch.UidValidity;
    }

    private async Task<T?> ReadMailboxAsync<T>(
        SourceAccount account,
        Func<MailboxCredential, CancellationToken, Task<T>> read,
        bool recordCredentialFailure,
        CancellationToken cancellationToken)
        where T : class
    {
        var credential = await ResolveCredentialAsync(account, recordCredentialFailure, cancellationToken);
        if (credential is null)
        {
            return null;
        }

        try
        {
            return await read(credential, cancellationToken);
        }
        catch (MailboxLoginRejectedException) when (credential.IsAccessToken)
        {
            credentials.DiscardRejectedAccessToken(account.Id);
            logger.LogWarning("The mail server rejected the access token of source account {AccountId}; trying once with a new one", account.Id);
        }

        var renewed = await ResolveCredentialAsync(account, recordCredentialFailure, cancellationToken);
        if (renewed is null)
        {
            return null;
        }

        try
        {
            return await read(renewed, cancellationToken);
        }
        catch (MailboxLoginRejectedException)
        {
            credentials.DiscardRejectedAccessToken(account.Id);
            throw;
        }
    }

    private async Task<MailboxCredential?> ResolveCredentialAsync(
        SourceAccount account, bool recordFailure, CancellationToken cancellationToken)
    {
        var resolution = await credentials.ResolveAsync(account, cancellationToken);
        if (resolution.Credential is { } credential)
        {
            return credential;
        }

        logger.LogWarning("Source account {AccountId} was not read: {CredentialStatus}", account.Id, resolution.Status);
        if (recordFailure)
        {
            await accounts.SaveSyncStateAsync(
                account.Id, account.UidValidity, account.LastSeenUid, CredentialErrors.For(resolution.Status), clock.UtcNow, cancellationToken);
        }

        return null;
    }

    private async Task RecheckStoredBulkAsync(
        SourceAccount account, long uidValidity, ConfiguredLlm llm, PipelineCounters counters, CancellationToken cancellationToken)
    {
        var candidates = await messages.ListUncheckedBulkAsync(
            account.Id, BulkCheckDefaults.MaxCheckTries, counters.StoredUncheckedThisPass, BulkCheckDefaults.RecheckLimitPerAccount,
            cancellationToken);
        foreach (var messageRef in candidates)
        {
            if (!ExternalMessageId.TryParse(messageRef.ExternalId, out var storedUidValidity, out var uid) || storedUidValidity != uidValidity)
            {
                await MarkGoneAsync(messageRef, counters, cancellationToken);
                continue;
            }

            if (messageRef.BulkPromoted)
            {
                if (counters.ProviderDown)
                {
                    counters.LlmUnavailable++;
                    return;
                }

                if (await Processor.IsBudgetUsedUpAsync(cancellationToken))
                {
                    counters.SkippedForBudget++;
                    return;
                }

                if (!await PromoteStoredAsync(account, messageRef, storedUidValidity, uid, llm, counters, cancellationToken))
                {
                    return;
                }

                continue;
            }

            var decision = await Processor.PreCheckBulkAsync(account, messageRef, StoredAsMessage(messageRef, uid), llm, counters, cancellationToken);
            if (decision == BulkDecision.NotPossible)
            {
                return;
            }

            if (decision == BulkDecision.Refused)
            {
                messageRef.BulkPreChecked = true;
                messageRef.BulkPromoted = false;
                await Processor.MarkRefusedByAiExclusionAsync(messageRef, counters, cancellationToken);
                continue;
            }

            counters.BulkRechecked++;
            if (decision == BulkDecision.Promote)
            {
                messageRef.BulkPromoted = true;
                await messages.SaveStateAsync(messageRef, null, cancellationToken);
                if (!await PromoteStoredAsync(account, messageRef, storedUidValidity, uid, llm, counters, cancellationToken))
                {
                    return;
                }

                continue;
            }

            if (decision == BulkDecision.NoAnswer)
            {
                MessageProcessor.RegisterNoAnswer(messageRef, counters);
            }
            else
            {
                messageRef.BulkPreChecked = true;
            }

            await messages.SaveStateAsync(messageRef, null, cancellationToken);
        }
    }

    private async Task<bool> PromoteStoredAsync(
        SourceAccount account,
        MessageRef messageRef,
        long uidValidity,
        long uid,
        ConfiguredLlm llm,
        PipelineCounters counters,
        CancellationToken cancellationToken)
    {
        var fetch = await ReadMailboxAsync(
            account,
            (credential, token) => reader.FetchStoredAsync(account, credential, uidValidity, uid, token),
            recordCredentialFailure: false,
            cancellationToken);
        if (fetch is null)
        {
            return false;
        }

        if (fetch.Status is StoredMessageStatus.Gone or StoredMessageStatus.FolderChanged)
        {
            await MarkGoneAsync(messageRef, counters, cancellationToken);
            return true;
        }

        if (fetch.Message is not { } message)
        {
            logger.LogWarning("Stored message {MessageRefId} could not be read again", messageRef.Id);
            await Processor.RegisterFailedAttemptAsync(messageRef, counters, cancellationToken);
            return true;
        }

        switch (await Processor.DistillAndStoreAsync(account, messageRef, message, llm, counters, cancellationToken))
        {
            case DistillStep.Distilled:
                counters.BulkRecheckPromoted++;
                return true;
            case DistillStep.BudgetUsedUp:
                counters.SkippedForBudget++;
                return false;
            case DistillStep.ProviderUnavailable:
                counters.LlmUnavailable++;
                return false;
            default:
                return true;
        }
    }

    private async Task MarkGoneAsync(MessageRef messageRef, PipelineCounters counters, CancellationToken cancellationToken)
    {
        messageRef.BulkPreChecked = true;
        messageRef.BulkPromoted = false;
        await messages.SaveStateAsync(messageRef, null, cancellationToken);
        counters.BulkRecheckGone++;
    }

    private async Task<bool> ProcessUnreadableAsync(
        SourceAccount account, long uidValidity, long uid, PipelineCounters counters, CancellationToken cancellationToken)
    {
        var externalId = ExternalMessageId.Build(uidValidity, uid);
        var messageRef = await messages.FindRefAsync(account.Id, externalId, cancellationToken);
        if (messageRef is null)
        {
            messageRef = NewUnreadableRef(account.Id, externalId);
            await messages.AddRefAsync(messageRef, cancellationToken);
        }

        if (messageRef.State != ProcessingState.Pending)
        {
            return true;
        }

        logger.LogWarning("Message {Uid} of source account {AccountId} could not be read", uid, account.Id);
        return await Processor.RegisterFailedAttemptAsync(messageRef, counters, cancellationToken);
    }

    private static SourceMessage StoredAsMessage(MessageRef messageRef, long uid) => new(
        uid, messageRef.ExternalId, messageRef.SenderName, messageRef.SenderAddress, messageRef.Subject, messageRef.ReceivedUtc,
        string.Empty, IsBulk: true, messageRef.Platform);

    private MessageRef NewUnreadableRef(Guid accountId, string externalId) => new()
    {
        Id = Guid.NewGuid(),
        SourceAccountId = accountId,
        ExternalId = externalId,
        Platform = MessagePlatform.Mail,
        ReceivedUtc = clock.UtcNow,
        State = ProcessingState.Pending,
        CreatedUtc = clock.UtcNow,
    };
}
