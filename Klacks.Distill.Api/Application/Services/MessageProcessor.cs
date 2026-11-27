// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The per-message rules of a pass, shared by every source kind: find or add the reference, the bulk pre-check, the LLM gates (no
/// usable model, provider down, budget used up), distilling and storing the note, and the attempt counting (three attempts, then
/// failed; a storage failure uses an attempt). A reference refused by a model-facing component (<see cref="AiExcludedMessageException"/>)
/// is logged as an error with its id only and marked failed at once. Moved unchanged from <see cref="DistillPipeline"/>; it logs
/// through the pipeline's logger so log lines keep their category and templates.
/// </summary>
/// <param name="messages">Message references and notes</param>
/// <param name="usage">Daily token counter for the budget</param>
/// <param name="distiller">Turns one message into a note</param>
/// <param name="bulkChecker">Decides from sender and subject alone whether a bulk message deserves a full look</param>
/// <param name="clock">UTC now and the installation's "today"</param>
/// <param name="settings">Daily token budget and note language, read once per pass</param>
/// <param name="logger">The pipeline's logger</param>
internal sealed class MessageProcessor(
    IMessageRepository messages,
    ILlmUsageRepository usage,
    IMessageDistiller distiller,
    IBulkRelevanceChecker bulkChecker,
    IDistillClock clock,
    IDistillSettingsProvider settings,
    ILogger logger)
{
    internal async Task<MessageStep> ProcessMessageAsync(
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

        if (message.IsBulk && !messageRef.BulkPreChecked)
        {
            var decision = await PreCheckBulkAsync(account, messageRef, message, llm, counters, cancellationToken);
            if (decision == BulkDecision.Refused)
            {
                messageRef.BulkPreChecked = true;
                await MarkRefusedByAiExclusionAsync(messageRef, counters, cancellationToken);
                return MessageStep.Passed;
            }

            if (decision != BulkDecision.Promote)
            {
                messageRef.State = ProcessingState.Bulk;
                messageRef.BulkPreChecked = decision == BulkDecision.KeepChecked;
                if (decision == BulkDecision.NoAnswer)
                {
                    RegisterNoAnswer(messageRef, counters);
                }

                if (!await TrySaveStateAsync(messageRef, null, cancellationToken))
                {
                    return await FailedAttemptStepAsync(messageRef, counters, cancellationToken);
                }

                counters.Bulk++;
                if (!messageRef.BulkPreChecked)
                {
                    counters.BulkUnchecked++;
                    counters.StoredUncheckedThisPass.Add(messageRef.Id);
                }

                return MessageStep.Passed;
            }

            messageRef.BulkPreChecked = true;
            await TrySaveStateAsync(messageRef, null, cancellationToken);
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

        switch (await DistillAndStoreAsync(account, messageRef, message, llm, counters, cancellationToken))
        {
            case DistillStep.Distilled:
                counters.Distilled++;
                return MessageStep.Passed;
            case DistillStep.AttemptsExhausted:
                return MessageStep.Passed;
            case DistillStep.BudgetUsedUp:
                counters.SkippedForBudget++;
                return MessageStep.Blocked;
            case DistillStep.ProviderUnavailable:
                counters.LlmUnavailable++;
                return MessageStep.LlmUnavailable;
            default:
                return MessageStep.Blocked;
        }
    }

    internal async Task<DistillStep> DistillAndStoreAsync(
        SourceAccount account, MessageRef messageRef, SourceMessage message, ConfiguredLlm llm, PipelineCounters counters,
        CancellationToken cancellationToken)
    {
        if (await IsBudgetUsedUpAsync(cancellationToken))
        {
            return DistillStep.BudgetUsedUp;
        }

        var noteLanguage = (await settings.GetAsync(cancellationToken)).NoteLanguage;

        DistillOutcome outcome;
        try
        {
            outcome = await distiller.DistillAsync(llm, account, messageRef, message, noteLanguage, cancellationToken);
        }
        catch (AiExcludedMessageException)
        {
            await MarkRefusedByAiExclusionAsync(messageRef, counters, cancellationToken);
            return DistillStep.AttemptsExhausted;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Message {MessageRefId} could not be distilled ({ExceptionType})", messageRef.Id, exception.GetType().Name);
            return await AttemptStepAsync(messageRef, counters, cancellationToken);
        }

        await usage.AddAsync(clock.Today, outcome.InputTokens, outcome.OutputTokens, cancellationToken);
        if (outcome.ProviderUnavailable)
        {
            counters.ProviderDown = true;
            return DistillStep.ProviderUnavailable;
        }

        if (outcome.Note is null)
        {
            return await AttemptStepAsync(messageRef, counters, cancellationToken);
        }

        messageRef.State = ProcessingState.Distilled;
        if (!await TrySaveStateAsync(messageRef, NewNote(messageRef.Id, outcome.Note), cancellationToken))
        {
            return await AttemptStepAsync(messageRef, counters, cancellationToken);
        }

        return DistillStep.Distilled;
    }

    internal async Task<BulkDecision> PreCheckBulkAsync(
        SourceAccount account, MessageRef messageRef, SourceMessage message, ConfiguredLlm? llm, PipelineCounters counters,
        CancellationToken cancellationToken)
    {
        if (llm is null || counters.ProviderDown || await IsBudgetUsedUpAsync(cancellationToken))
        {
            return BulkDecision.NotPossible;
        }

        BulkCheckOutcome outcome;
        try
        {
            outcome = await bulkChecker.CheckAsync(llm, account, messageRef, message, cancellationToken);
        }
        catch (AiExcludedMessageException)
        {
            return BulkDecision.Refused;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Bulk message {MessageRefId} could not be checked ({ExceptionType})", messageRef.Id, exception.GetType().Name);
            return BulkDecision.NoAnswer;
        }

        await usage.AddAsync(clock.Today, outcome.InputTokens, outcome.OutputTokens, cancellationToken);
        if (outcome.ProviderUnavailable)
        {
            counters.ProviderDown = true;
            return BulkDecision.NotPossible;
        }

        return outcome.DeservesFullLook switch
        {
            true => BulkDecision.Promote,
            false => BulkDecision.KeepChecked,
            null => BulkDecision.NoAnswer,
        };
    }

    internal async Task<bool> IsBudgetUsedUpAsync(CancellationToken cancellationToken) =>
        await usage.GetTotalTokensAsync(clock.Today, cancellationToken) >= (await settings.GetAsync(cancellationToken)).DailyTokenBudget;

    internal async Task MarkRefusedByAiExclusionAsync(MessageRef messageRef, PipelineCounters counters, CancellationToken cancellationToken)
    {
        logger.LogError(
            "Message {MessageRefId} was handed to a model-facing component although it may not reach a model; it is marked failed",
            messageRef.Id);
        messageRef.State = ProcessingState.Failed;
        counters.Failed++;
        await messages.SaveStateAsync(messageRef, null, cancellationToken);
    }

    internal async Task<bool> RegisterFailedAttemptAsync(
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

    internal static void RegisterNoAnswer(MessageRef messageRef, PipelineCounters counters)
    {
        messageRef.BulkCheckTries++;
        if (messageRef.BulkCheckTries >= BulkCheckDefaults.MaxCheckTries)
        {
            messageRef.BulkPreChecked = true;
            counters.BulkRecheckGivenUp++;
        }
    }

    private async Task<MessageStep> FailedAttemptStepAsync(
        MessageRef messageRef, PipelineCounters counters, CancellationToken cancellationToken) =>
        await RegisterFailedAttemptAsync(messageRef, counters, cancellationToken) ? MessageStep.Passed : MessageStep.Blocked;

    private async Task<DistillStep> AttemptStepAsync(MessageRef messageRef, PipelineCounters counters, CancellationToken cancellationToken) =>
        await RegisterFailedAttemptAsync(messageRef, counters, cancellationToken) ? DistillStep.AttemptsExhausted : DistillStep.AttemptUsed;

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
