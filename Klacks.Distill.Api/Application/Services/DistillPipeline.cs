// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// One pass over all enabled source accounts: fetch what is new, store a reference, distill, store the
/// note. A message recognised as bulk first gets a relevance pre-check on sender and subject only: when it deserves a full look it
/// takes the normal path, otherwise (or when no pre-check is possible: no usable LLM, budget used up, provider unavailable, no clean
/// answer) it is stored as bulk and the pass goes on, so the pre-check never blocks a mailbox. A message that could not be distilled is not passed, so the next pass fetches it again; after
/// the last attempt it is marked failed. A message the reader could not read gets the same attempt counting, but
/// only once every earlier message of the pass was passed. The default LLM model is resolved once per pass and handed to the
/// distiller for every message; without a usable one only bulk mail is handled and the other messages wait
/// without using an attempt. When the provider itself fails (an error result or an unreachable endpoint), the message that met the failure
/// is not at fault: it uses no attempt, no further LLM call is made in this pass, bulk mail behind it is still stored, and the other messages
/// are counted as waiting; the mailbox position stays before the first waiting message. A failing account never stops the other accounts.
/// An account whose login credential cannot be produced (stored secret unreadable, Microsoft sign-in needed, not configured or not
/// reachable) is not read and uses no attempt; its last error names the reason and its mailbox position stays. When the mail server
/// refuses an access token, the token is dropped and the account is read exactly once more with a new one; a second refusal is recorded
/// like any other account failure.
/// </summary>
/// <param name="accounts">Source accounts and their sync state</param>
/// <param name="messages">Message references and notes</param>
/// <param name="usage">Daily token counter for the budget</param>
/// <param name="reader">Reads new messages of an account</param>
/// <param name="distiller">Turns one message into a note</param>
/// <param name="bulkChecker">Decides from sender and subject alone whether a bulk message deserves a full look</param>
/// <param name="credentials">Produces the login credential of an account (password or Microsoft access token)</param>
/// <param name="clock">UTC now and the installation's "today"</param>
/// <param name="llmFactory">Resolves the default LLM model once per pass</param>
/// <param name="options">Daily token budget</param>
/// <param name="logger">Logs failures without message content</param>
public sealed class DistillPipeline(
    ISourceAccountRepository accounts,
    IMessageRepository messages,
    ILlmUsageRepository usage,
    ISourceReader reader,
    IMessageDistiller distiller,
    IBulkRelevanceChecker bulkChecker,
    IMailboxCredentialResolver credentials,
    IDistillClock clock,
    ILlmProviderFactory llmFactory,
    IOptions<DistillOptions> options,
    ILogger<DistillPipeline> logger) : IDistillPipeline
{
    private enum BulkDecision
    {
        KeepChecked,
        KeepUnchecked,
        Promote,
    }

    private enum MessageStep
    {
        Passed,
        Blocked,
        LlmUnavailable,
    }

    public async Task<PipelineRunResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        var counters = new PipelineCounters();
        var llm = await llmFactory.ResolveDefaultAsync(cancellationToken);

        foreach (var account in await accounts.ListEnabledAsync(cancellationToken))
        {
            try
            {
                await ProcessAccountAsync(account, llm, counters, cancellationToken);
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

        return counters.ToResult();
    }

    private async Task ProcessAccountAsync(
        SourceAccount account, ConfiguredLlm? llm, PipelineCounters counters, CancellationToken cancellationToken)
    {
        var fetch = await FetchAsync(account, cancellationToken);
        if (fetch is null)
        {
            return;
        }

        var lastSeen = account.UidValidity == fetch.UidValidity ? account.LastSeenUid : null;

        var allPassed = true;
        var advancing = true;
        foreach (var message in fetch.Messages.OrderBy(message => message.Uid))
        {
            counters.Fetched++;
            var step = await ProcessMessageAsync(account, message, llm, counters, cancellationToken);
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
    }

    private async Task<SourceFetchResult?> FetchAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        var credential = await ResolveCredentialAsync(account, cancellationToken);
        if (credential is null)
        {
            return null;
        }

        try
        {
            return await reader.FetchNewAsync(account, credential, cancellationToken);
        }
        catch (MailboxLoginRejectedException) when (credential.IsAccessToken)
        {
            credentials.DiscardRejectedAccessToken(account.Id);
            logger.LogWarning("The mail server rejected the access token of source account {AccountId}; trying once with a new one", account.Id);
        }

        var renewed = await ResolveCredentialAsync(account, cancellationToken);
        if (renewed is null)
        {
            return null;
        }

        try
        {
            return await reader.FetchNewAsync(account, renewed, cancellationToken);
        }
        catch (MailboxLoginRejectedException)
        {
            credentials.DiscardRejectedAccessToken(account.Id);
            throw;
        }
    }

    private async Task<MailboxCredential?> ResolveCredentialAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        var resolution = await credentials.ResolveAsync(account, cancellationToken);
        if (resolution.Credential is { } credential)
        {
            return credential;
        }

        logger.LogWarning("Source account {AccountId} was not read: {CredentialStatus}", account.Id, resolution.Status);
        await accounts.SaveSyncStateAsync(
            account.Id, account.UidValidity, account.LastSeenUid, CredentialError(resolution.Status), clock.UtcNow, cancellationToken);
        return null;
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
        return await RegisterFailedAttemptAsync(messageRef, counters, cancellationToken);
    }

    private async Task<MessageStep> ProcessMessageAsync(
        SourceAccount account, SourceMessage message, ConfiguredLlm? llm, PipelineCounters counters, CancellationToken cancellationToken)
    {
        var messageRef = await messages.FindRefAsync(account.Id, message.ExternalId, cancellationToken);
        if (messageRef is null)
        {
            messageRef = NewRef(account.Id, message);
            await messages.AddRefAsync(messageRef, cancellationToken);
        }

        if (messageRef.State != ProcessingState.Pending)
        {
            return MessageStep.Passed;
        }

        if (message.IsBulk)
        {
            var decision = await PreCheckBulkAsync(messageRef, message, llm, counters, cancellationToken);
            if (decision != BulkDecision.Promote)
            {
                messageRef.State = ProcessingState.Bulk;
                messageRef.BulkPreChecked = decision == BulkDecision.KeepChecked;
                if (!await TrySaveStateAsync(messageRef, null, cancellationToken))
                {
                    return await FailedAttemptStepAsync(messageRef, counters, cancellationToken);
                }

                counters.Bulk++;
                if (!messageRef.BulkPreChecked)
                {
                    counters.BulkUnchecked++;
                }

                return MessageStep.Passed;
            }

            counters.BulkPromoted++;
        }

        if (llm is null)
        {
            counters.SkippedNoLlm++;
            return MessageStep.Blocked;
        }

        if (counters.ProviderDown)
        {
            counters.LlmUnavailable++;
            return MessageStep.LlmUnavailable;
        }

        if (await IsBudgetUsedUpAsync(cancellationToken))
        {
            counters.SkippedForBudget++;
            return MessageStep.Blocked;
        }

        DistillOutcome outcome;
        try
        {
            outcome = await distiller.DistillAsync(llm, message, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Message {MessageRefId} could not be distilled ({ExceptionType})", messageRef.Id, exception.GetType().Name);
            return await FailedAttemptStepAsync(messageRef, counters, cancellationToken);
        }

        await usage.AddAsync(clock.Today, outcome.InputTokens, outcome.OutputTokens, cancellationToken);
        if (outcome.ProviderUnavailable)
        {
            counters.ProviderDown = true;
            counters.LlmUnavailable++;
            return MessageStep.LlmUnavailable;
        }

        if (outcome.Note is null)
        {
            return await FailedAttemptStepAsync(messageRef, counters, cancellationToken);
        }

        messageRef.State = ProcessingState.Distilled;
        if (!await TrySaveStateAsync(messageRef, NewNote(messageRef.Id, outcome.Note), cancellationToken))
        {
            return await FailedAttemptStepAsync(messageRef, counters, cancellationToken);
        }

        counters.Distilled++;
        return MessageStep.Passed;
    }

    private async Task<BulkDecision> PreCheckBulkAsync(
        MessageRef messageRef, SourceMessage message, ConfiguredLlm? llm, PipelineCounters counters, CancellationToken cancellationToken)
    {
        if (llm is null || counters.ProviderDown || await IsBudgetUsedUpAsync(cancellationToken))
        {
            return BulkDecision.KeepUnchecked;
        }

        BulkCheckOutcome outcome;
        try
        {
            outcome = await bulkChecker.CheckAsync(llm, message, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Bulk message {MessageRefId} could not be checked ({ExceptionType})", messageRef.Id, exception.GetType().Name);
            return BulkDecision.KeepUnchecked;
        }

        await usage.AddAsync(clock.Today, outcome.InputTokens, outcome.OutputTokens, cancellationToken);
        if (outcome.ProviderUnavailable)
        {
            counters.ProviderDown = true;
            return BulkDecision.KeepUnchecked;
        }

        return outcome.DeservesFullLook switch
        {
            true => BulkDecision.Promote,
            false => BulkDecision.KeepChecked,
            null => BulkDecision.KeepUnchecked,
        };
    }

    private async Task<bool> IsBudgetUsedUpAsync(CancellationToken cancellationToken) =>
        await usage.GetTotalTokensAsync(clock.Today, cancellationToken) >= options.Value.DailyTokenBudget;

    private async Task<MessageStep> FailedAttemptStepAsync(
        MessageRef messageRef, PipelineCounters counters, CancellationToken cancellationToken) =>
        await RegisterFailedAttemptAsync(messageRef, counters, cancellationToken) ? MessageStep.Passed : MessageStep.Blocked;

    private async Task<bool> TrySaveStateAsync(MessageRef messageRef, MessageNote? note, CancellationToken cancellationToken)
    {
        try
        {
            await messages.SaveStateAsync(messageRef, note, cancellationToken);
            return true;
        }
        catch (MessageStorageException exception)
        {
            messages.DiscardUnsavedChanges();
            logger.LogWarning(
                "Message {MessageRefId} could not be stored ({ExceptionType})", messageRef.Id, exception.InnerException?.GetType().Name);
            return false;
        }
    }

    private async Task<bool> RegisterFailedAttemptAsync(
        MessageRef messageRef, PipelineCounters counters, CancellationToken cancellationToken)
    {
        messageRef.Attempts++;
        var exhausted = messageRef.Attempts >= PipelineDefaults.MaxMessageAttempts;
        if (exhausted)
        {
            messageRef.State = ProcessingState.Failed;
            counters.Failed++;
        }
        else
        {
            counters.Deferred++;
        }

        await messages.SaveStateAsync(messageRef, null, cancellationToken);
        return exhausted;
    }

    private static string CredentialError(MailboxCredentialStatus status) => status switch
    {
        MailboxCredentialStatus.SignInRequired => SourceAccountErrors.SignInRequired,
        MailboxCredentialStatus.SignInNotConfigured => SourceAccountErrors.SignInNotConfigured,
        MailboxCredentialStatus.SignInServiceUnreachable => SourceAccountErrors.SignInServiceUnreachable,
        _ => nameof(CryptographicException),
    };

    private MessageRef NewRef(Guid accountId, SourceMessage message) => new()
    {
        Id = Guid.NewGuid(),
        SourceAccountId = accountId,
        ExternalId = message.ExternalId,
        Platform = message.Platform,
        SenderName = TextSanitizer.Clean(message.SenderName, FieldLimits.NameLength, allowLineBreaks: false),
        SenderAddress = TextSanitizer.Clean(message.SenderAddress, FieldLimits.HostLength, allowLineBreaks: false),
        Subject = TextSanitizer.Clean(message.Subject, FieldLimits.SubjectLength, allowLineBreaks: false),
        ReceivedUtc = message.ReceivedUtc,
        State = ProcessingState.Pending,
        CreatedUtc = clock.UtcNow,
    };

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

    private MessageNote NewNote(Guid messageRefId, DistilledNote note) => new()
    {
        Id = Guid.NewGuid(),
        MessageRefId = messageRefId,
        Topic = TextSanitizer.Clean(note.Topic, FieldLimits.TopicLength, allowLineBreaks: false),
        Gist = TextSanitizer.Clean(note.Gist, FieldLimits.GistLength, allowLineBreaks: true),
        ExpectedAction = note.ExpectedAction is null ? null : TextSanitizer.Clean(note.ExpectedAction, FieldLimits.GistLength, allowLineBreaks: true),
        Deadline = note.Deadline,
        Importance = NoteImportanceFloor.Apply(note.Kind, note.Importance),
        Kind = note.Kind,
        Reason = TextSanitizer.Clean(note.Reason, FieldLimits.ReasonLength, allowLineBreaks: false),
        Language = TextSanitizer.Clean(note.Language, FieldLimits.LanguageLength, allowLineBreaks: false),
        CreatedUtc = clock.UtcNow,
        ExpiresUtc = clock.UtcNow.AddDays(PipelineDefaults.NoteRetentionDays),
    };
}
