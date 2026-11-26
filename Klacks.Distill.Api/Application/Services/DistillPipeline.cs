// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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
/// note. A message that could not be distilled is not passed, so the next pass fetches it again; after
/// the last attempt it is marked failed. A message the reader could not read gets the same attempt counting, but
/// only once every earlier message of the pass was passed. The default LLM model is resolved once per pass and handed to the
/// distiller for every message; without a usable one only bulk mail is handled and the other messages wait
/// without using an attempt. A failing account never stops the other accounts.
/// </summary>
/// <param name="accounts">Source accounts and their sync state</param>
/// <param name="messages">Message references and notes</param>
/// <param name="usage">Daily token counter for the budget</param>
/// <param name="reader">Reads new messages of an account</param>
/// <param name="distiller">Turns one message into a note</param>
/// <param name="protector">Decrypts the stored account secret</param>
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
    ISecretProtector protector,
    IDistillClock clock,
    ILlmProviderFactory llmFactory,
    IOptions<DistillOptions> options,
    ILogger<DistillPipeline> logger) : IDistillPipeline
{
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
                logger.LogWarning(exception, "Source account {AccountId} could not be processed", account.Id);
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
        var secret = protector.Unprotect(account.ProtectedSecret);
        var fetch = await reader.FetchNewAsync(account, secret, cancellationToken);
        var lastSeen = account.UidValidity == fetch.UidValidity ? account.LastSeenUid : null;

        var allPassed = true;
        foreach (var message in fetch.Messages.OrderBy(message => message.Uid))
        {
            counters.Fetched++;
            if (!await ProcessMessageAsync(account, message, llm, counters, cancellationToken))
            {
                allPassed = false;
                break;
            }

            lastSeen = message.Uid;
        }

        if (allPassed
            && fetch.UnreadableUid is { } unreadableUid
            && await ProcessUnreadableAsync(account, fetch.UidValidity, unreadableUid, counters, cancellationToken))
        {
            lastSeen = unreadableUid;
        }

        await accounts.SaveSyncStateAsync(account.Id, fetch.UidValidity, lastSeen, null, clock.UtcNow, cancellationToken);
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

    private async Task<bool> ProcessMessageAsync(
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
            return true;
        }

        if (message.IsBulk)
        {
            messageRef.State = ProcessingState.Bulk;
            if (!await TrySaveStateAsync(messageRef, null, cancellationToken))
            {
                return await RegisterFailedAttemptAsync(messageRef, counters, cancellationToken);
            }

            counters.Bulk++;
            return true;
        }

        if (llm is null)
        {
            counters.SkippedNoLlm++;
            return false;
        }

        if (await usage.GetTotalTokensAsync(clock.Today, cancellationToken) >= options.Value.DailyTokenBudget)
        {
            counters.SkippedForBudget++;
            return false;
        }

        DistillOutcome outcome;
        try
        {
            outcome = await distiller.DistillAsync(llm, message, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Message {MessageRefId} could not be distilled", messageRef.Id);
            return await RegisterFailedAttemptAsync(messageRef, counters, cancellationToken);
        }

        await usage.AddAsync(clock.Today, outcome.InputTokens, outcome.OutputTokens, cancellationToken);
        if (outcome.Note is null)
        {
            return await RegisterFailedAttemptAsync(messageRef, counters, cancellationToken);
        }

        messageRef.State = ProcessingState.Distilled;
        if (!await TrySaveStateAsync(messageRef, NewNote(messageRef.Id, outcome.Note), cancellationToken))
        {
            return await RegisterFailedAttemptAsync(messageRef, counters, cancellationToken);
        }

        counters.Distilled++;
        return true;
    }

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
        Importance = note.Importance,
        Reason = TextSanitizer.Clean(note.Reason, FieldLimits.ReasonLength, allowLineBreaks: false),
        Language = TextSanitizer.Clean(note.Language, FieldLimits.LanguageLength, allowLineBreaks: false),
        CreatedUtc = clock.UtcNow,
        ExpiresUtc = clock.UtcNow.AddDays(PipelineDefaults.NoteRetentionDays),
    };
}
