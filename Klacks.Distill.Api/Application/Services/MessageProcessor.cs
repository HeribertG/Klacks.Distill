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
/// The per-message rules of a pass, shared by every source kind: find or add the reference, the warning of a forged service mail, the
/// NotifyOnly branch, the bulk pre-check,
/// the LLM gates (no usable model, provider down, budget used up), distilling and storing the note, and the attempt counting (three
/// attempts, then failed; a storage failure uses an attempt). A message whose platform is not among the platforms of its account's kind
/// (<see cref="SourceAccountKinds.PlatformsOf"/>, the kind read again right before: Slack only for Slack, Telegram only for Telegram,
/// for a mailbox Mail and the platforms recognised from a mail's sender, such as a LinkedIn or Reddit notification) is refused before
/// anything is stored with <see cref="SourcePlatformMismatchException"/>: a reader defect that ends the account's pass (an account of a
/// pair no pass reads has no platform; its messages take the no-AI path below). A message of a chat account received at or before
/// the retention floor (<see cref="RetentionFloor"/>) is passed over before anything is stored, also when the reader delivered it;
/// the reader's cursors are stored as it returned them. A reference is flagged "excluded from
/// AI" at capture when the mode the message was read with, or the account's effective mode right now, is NotifyOnly (the effective mode is
/// decided by the ACCOUNT's kind and stored choice, never by the reader; a reader that read more strictly than it was told, as the Telegram
/// reader does after it has re-read the account, says so in <see cref="ChatFetchResult.ReadMode"/>, and the chat pass hands that mode on), and never unflagged. A flagged reference, and every pending reference of an account that is NotifyOnly
/// now, gets the template note (with the account's preview when it is on and the message is at hand) before the bulk check and every
/// LLM gate: no model, a budget of 0 or a provider that is down never blocks it, no token is counted, and it uses no attempt unless
/// storing fails. A new mail reference stores the service verdict (<see cref="ServiceAuthenticityRule"/>, decided once from the
/// reader's facts and the provider row of the account's host; a reference found again keeps its verdict). A reference whose stored
/// verdict is Failed gets the fixed warning note right before the NotifyOnly branch (also when it is read without AI), before the
/// bulk check and every LLM gate, and keeps no Message-ID; a verified notification of a known service skips the bulk check (<see cref="ServiceNotificationRule"/>). Before anything is handed to the distiller or the bulk checker, the reference is checked with
/// <see cref="AiExclusionGuard"/>; a reference that may not reach a model (here, or refused by a model-facing component with
/// <see cref="AiExcludedMessageException"/>) is a programming error: it is logged as an error with its id only and marked failed at
/// once. Right before a chat message with context is distilled, the context ids are checked again against the references excluded
/// from AI (and every line older than the retention floor, or without a readable send time (Slack's id, or the line's own time), is dropped first: a purged reference no
/// longer carries its exclusion) (one ids-only query, so a reference flagged earlier in the same pass counts); such lines are dropped and the distiller gets
/// the excluded ids, so it refuses any that slipped through. A group message is captured with the group label of the note language as its subject (<see cref="ChatNoteTextSelector"/>);
/// every other subject is stored as the reader gave it. The preview switch of the account is absolute: with it off, no template note
/// carries message text, whatever mode the reference was captured or delivered in. Before each chat message (and, in the re-read,
/// before each template note and each model call) the account's kind, mode, preview switch, bot switch and enabled flag are read again
/// by key and the fresh values decide; a chat account that is gone or disabled stops being handled in this pass, without an error. A new
/// message from a bot or an app (<see cref="SourceMessage.IsFromBot"/>) of an account whose bot switch is off by now is passed over
/// without a reference, like one the reader skipped; references stored earlier stay. Likewise, right before a model call the context
/// lines from a bot or an app (<see cref="ChatContextLine.IsFromBot"/>) are dropped while the account's bot switch is off by then,
/// before the context is checked against the references excluded from AI. A new reference stores whether a bot or an app sent the
/// message (<see cref="MessageRef.SenderIsBot"/>). A message the
/// reader delivered in NotifyOnly mode is handled and flagged as notify-only even when the account is Distill again by now. It logs through the pipeline's logger so log lines
/// keep their category and templates.
/// A linked-device line goes through <see cref="NotifyLinkedDeviceAsync"/>: the same refresh, platform check by the account's kind,
/// retention floor, bot switch, reference and note rules, but the reference and its note are written in one transaction
/// (<see cref="IMessageRepository.AddNotifiedRefAsync"/>) and the result is an explicit <see cref="LinkedDeviceIntakeOutcome"/>,
/// because the helper acknowledges the network only for a stored line.
/// The order after a model call is: the token usage first, then the note (or the bulk verdict). The usage write is caught, so a refused
/// usage write never keeps the paid note from being stored; the note's own save and its attempt counting are the same as without a
/// usage failure. Usage first rather than note first, because a usage refusal of PostgreSQL class 22 or 23 must still leave before the
/// note and count against the mail (a note stored first would mark the mail done, and the skip rule could never take it), and rather
/// than one transaction, because the repositories commit each write on its own and a transaction would roll the paid note back with a
/// failing usage row, and roll a stored usage row back with a failing note. The tokens of a refused usage write are kept in the
/// process's <see cref="UsageRecordingBreaker"/> and count toward the budget; after
/// <see cref="PipelineDefaults.FailedUsageWritesBeforeModelGateCloses"/> refusals in a row the model gate closes
/// (<see cref="PipelineCounters.ProviderDown"/> with <see cref="ModelGateCauses.UsageNotRecordable"/>) until a usage write succeeds.
/// A new note takes the read state the reader found when it read the message
/// (<see cref="SourceMessage.ReadStateAtCapture"/>), with the note's creation time as read time (read or gone) and check time, and
/// whether it was answered then (<see cref="SourceMessage.AnsweredAtCapture"/>); a note
/// without a message at hand, of a chat or of a linked device starts unknown.
/// A mail of a mailbox account that one of the owner's sender block rules holds back (<see cref="SenderBlockMatcher"/>, rules read once
/// per pass by <see cref="LoadBlockRulesAsync"/>) gets no reference, no note and no model call, right after its reference was built
/// and before anything is stored (so it never reaches the bulk check, NotifyOnly or a model); a pending reference found again is set to
/// checked bulk without a note (<see cref="TryHoldBackStoredAsync"/>, also used for stored bulk mail before its re-check). A reference
/// whose verdict is Failed is never held back: its warning note always comes. Each held-back mail counts one hit on its rule; a hit that
/// cannot be stored is logged and never fails the pass. Rules that cannot be read end the pass before any mail is read (fail closed).
/// The mailbox is never touched.
/// </summary>
/// <param name="accounts">Reads a chat account's mode, preview switch and enabled flag again before each message</param>
/// <param name="messages">Message references and notes</param>
/// <param name="usage">Daily token counter for the budget</param>
/// <param name="distiller">Turns one message into a note</param>
/// <param name="bulkChecker">Decides from sender and subject alone whether a bulk message deserves a full look</param>
/// <param name="clock">UTC now and the installation's "today"</param>
/// <param name="settings">Daily token budget and note language, read once per pass</param>
/// <param name="breaker">The process-wide tally of unstored usage and the model gate it closes</param>
/// <param name="logger">The pipeline's logger</param>
/// <param name="verdictProviders">The provider rows whose verdict is trusted (<see cref="TrustedVerdictProviders.All"/> when not given)</param>
/// <param name="blockRules">The owner's sender block rules; when not given, no mail is held back</param>
internal sealed class MessageProcessor(
    ISourceAccountRepository accounts,
    IMessageRepository messages,
    ILlmUsageRepository usage,
    IMessageDistiller distiller,
    IBulkRelevanceChecker bulkChecker,
    IDistillClock clock,
    IDistillSettingsProvider settings,
    UsageRecordingBreaker breaker,
    ILogger logger,
    IReadOnlyList<TrustedVerdictProvider>? verdictProviders = null,
    ISenderBlockRuleRepository? blockRules = null)
{
    private static readonly IReadOnlySet<string> NoExcludedIds = new HashSet<string>(StringComparer.Ordinal);

    private IReadOnlyList<SenderBlockRule> _rules = [];

    private readonly IReadOnlyList<TrustedVerdictProvider> _verdictProviders = verdictProviders ?? TrustedVerdictProviders.All;

    internal async Task<MessageStep> ProcessMessageAsync(
        SourceAccount account, SourceMessage message, ConfiguredLlm? llm, PipelineCounters counters, SourceProcessingMode readMode,
        CancellationToken cancellationToken)
    {
        if (!await RefreshAsync(account, cancellationToken))
        {
            return MessageStep.AccountStopped;
        }

        if (SourceAccountKinds.PlatformsOf(account) is { } platforms && !platforms.Contains(message.Platform))
        {
            throw new SourcePlatformMismatchException(account.Kind, message.Platform);
        }

        if (SourceAccountKinds.IsChat(account)
            && RetentionFloor.IsTooOld(message.ReceivedUtc, RetentionFloor.Of(clock.UtcNow, PipelineDefaults.NoteRetentionDays)))
        {
            return MessageStep.Passed;
        }

        if (message.IsFromBot && !account.IncludeBotMessages)
        {
            return MessageStep.Passed;
        }

        var readWithoutAi = readMode != SourceProcessingMode.Distill || HasNoTextToDistill(message);
        var messageRef = await messages.FindRefAsync(account.Id, message.ExternalId, cancellationToken);
        if (messageRef is null)
        {
            var verdict = VerdictOf(account, message);
            messageRef = NewRef(account, message, await SubjectOfAsync(message, cancellationToken), readWithoutAi, verdict);
            if (BlockingRuleOf(account, messageRef) is { } rule)
            {
                await RecordHitAsync(rule, cancellationToken);
                return MessageStep.Passed;
            }

            if (message.IsChatBacklog)
            {
                await messages.AddChatBacklogRefAsync(messageRef, cancellationToken);
            }
            else
            {
                await messages.AddRefAsync(messageRef, cancellationToken);
            }

            if (verdict.ClaimsService && verdict.Authenticity == ServiceAuthenticity.None)
            {
                counters.ServiceUnverified++;
            }
        }

        if (messageRef.State != ProcessingState.Pending)
        {
            return MessageStep.Passed;
        }

        if (messageRef.ServiceAuthenticity == ServiceAuthenticity.Failed)
        {
            return await WarnAsync(messageRef, message, counters, cancellationToken);
        }

        if (await TryHoldBackStoredAsync(account, messageRef, counters, cancellationToken) is { } heldBack)
        {
            return heldBack;
        }

        if (readWithoutAi || RequiresNotifyOnly(account, messageRef))
        {
            return await NotifyAsync(account, messageRef, message, counters, cancellationToken);
        }

        if (message.IsBulk && !messageRef.BulkPreChecked && !ServiceNotificationRule.SkipsBulkCheck(messageRef))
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

                MessageIdRetention.ForgetWhenNoNoteCanFollow(messageRef);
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

    /// <summary>
    /// Reads kind, mode, preview switch, bot switch and enabled flag of a chat account again by key and puts the fresh values on
    /// <paramref name="account"/>, so a change made while the pass runs takes effect for the next message. A mail account is not read
    /// again (its kind and mode cannot change).
    /// </summary>
    /// <returns>False when the account no longer exists or is disabled: its messages are not handled any further in this pass</returns>
    internal async Task<bool> RefreshAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (SourceAccountKinds.IsMailbox(account))
        {
            return true;
        }

        var state = await accounts.FindProcessingStateAsync(account.Id, cancellationToken);
        if (state is not { IsEnabled: true })
        {
            return false;
        }

        account.Kind = state.Kind;
        account.ProcessingMode = state.ProcessingMode;
        account.NotifyPreviewEnabled = state.NotifyPreviewEnabled;
        account.IncludeBotMessages = state.IncludeBotMessages;
        return true;
    }

    /// <summary>
    /// Reads the owner's sender block rules for this pass. A failure is not caught: the pass ends before any mail is read, so a
    /// mail of a hidden sender never reaches a model because its rule could not be read (the next pass tries again).
    /// </summary>
    internal async Task LoadBlockRulesAsync(CancellationToken cancellationToken) =>
        _rules = blockRules is null ? [] : await blockRules.ListAsync(cancellationToken);

    /// <summary>
    /// Holds back a stored mail reference that a sender block rule matches: it becomes checked bulk without a note and without its
    /// Message-ID, and is flagged excluded from AI, so no model (assistant, MCP, bulk re-check) ever sees it and no note follows. A reference of a chat account or with the verdict Failed is never held
    /// back.
    /// </summary>
    /// <returns>Null when no rule holds it back; otherwise the step of the message (passed, or the attempt counting when the save
    /// failed)</returns>
    internal async Task<MessageStep?> TryHoldBackStoredAsync(
        SourceAccount account, MessageRef messageRef, PipelineCounters counters, CancellationToken cancellationToken)
    {
        if (BlockingRuleOf(account, messageRef) is not { } rule)
        {
            return null;
        }

        messageRef.State = ProcessingState.Bulk;
        messageRef.BulkPreChecked = true;
        messageRef.BulkPromoted = false;
        messageRef.ExcludedFromAi = true;
        MessageIdRetention.ForgetWhenNoNoteCanFollow(messageRef);
        if (!await TrySaveStateAsync(messageRef, null, cancellationToken))
        {
            return await FailedAttemptStepAsync(messageRef, counters, cancellationToken);
        }

        await RecordHitAsync(rule, cancellationToken);
        return MessageStep.Passed;
    }

    private SenderBlockRule? BlockingRuleOf(SourceAccount account, MessageRef messageRef) =>
        SourceAccountKinds.IsMailbox(account)
            ? SenderBlockMatcher.FirstMatch(
                _rules, SenderBlockChannel.Mail, messageRef.SenderAddress, messageRef.Subject, messageRef.ServiceAuthenticity)
            : null;

    private async Task RecordHitAsync(SenderBlockRule rule, CancellationToken cancellationToken)
    {
        if (blockRules is null)
        {
            return;
        }

        try
        {
            await blockRules.RecordHitAsync(rule.Id, clock.UtcNow, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "The hit of sender block rule {RuleId} could not be counted ({ExceptionType})", rule.Id, exception.GetType().Name);
        }
    }

    internal static bool RequiresNotifyOnly(SourceAccount account, MessageRef messageRef) =>
        messageRef.ExcludedFromAi
        || SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode) == SourceProcessingMode.NotifyOnly;

    /// <summary>
    /// Writes the template note of a reference without any model. The preview is taken only from a message at hand (the reader's
    /// boundary already reduced it to the preview in NotifyOnly mode; a message without text gives its label key, also when it was
    /// delivered in Distill mode) and only while the account shows previews; a reference read again
    /// from the store alone (<paramref name="message"/> null, decision D12) gets the fixed sentence.
    /// </summary>
    internal async Task<MessageStep> NotifyAsync(
        SourceAccount account, MessageRef messageRef, SourceMessage? message, PipelineCounters counters, CancellationToken cancellationToken)
    {
        var noteLanguage = (await settings.GetAsync(cancellationToken)).NoteLanguage;
        var preview = account.NotifyPreviewEnabled && message is not null ? PreviewOf(message) : null;
        messageRef.State = ProcessingState.Distilled;
        var notifyOnly = NotifyOnlyNoteFactory.Create(messageRef, noteLanguage, preview);
        var note = NewNote(messageRef, notifyOnly.Note, notifyOnly.GistKind, message);
        if (!await TrySaveStateAsync(messageRef, note, cancellationToken))
        {
            return await FailedAttemptStepAsync(messageRef, counters, cancellationToken);
        }

        counters.Notified++;
        return MessageStep.Passed;
    }

    /// <summary>
    /// Stores one linked-device line as a reference and its NotifyOnly note in one transaction. The account is read again first; a
    /// gone, disabled or non-linked-device account is <see cref="LinkedDeviceIntakeOutcome.AccountGone"/>; a message whose platform is
    /// not the one of the account's kind is <see cref="LinkedDeviceIntakeOutcome.Invalid"/>; a message received at or before the
    /// retention floor (<see cref="RetentionFloor"/>, the same rule every chat reader applies) is
    /// <see cref="LinkedDeviceIntakeOutcome.TooOld"/> before anything is looked up or stored, so a message whose reference the purge
    /// removed is never noted again; a bot message while the bot switch is off is
    /// <see cref="LinkedDeviceIntakeOutcome.DroppedByRule"/> (no reference, as in every pass); a known external id is
    /// <see cref="LinkedDeviceIntakeOutcome.Duplicate"/>. The preview is used only while the account shows previews and the notice
    /// allows text; a disappearing or view-once message gets the fixed sentence S5. Every reference is excluded from AI. A database
    /// failure throws: the caller decides by looking for the note.
    /// </summary>
    internal async Task<LinkedDeviceIntakeOutcome> NotifyLinkedDeviceAsync(
        SourceAccount account, SourceMessage message, NoteNotice notice, CancellationToken cancellationToken)
    {
        if (!await RefreshAsync(account, cancellationToken) || !SourceAccountKinds.IsLinkedDevice(account))
        {
            return LinkedDeviceIntakeOutcome.AccountGone;
        }

        if (SourceAccountKinds.PlatformsOf(account) is not { } platforms || !platforms.Contains(message.Platform))
        {
            return LinkedDeviceIntakeOutcome.Invalid;
        }

        if (RetentionFloor.IsTooOld(message.ReceivedUtc, RetentionFloor.Of(clock.UtcNow, PipelineDefaults.NoteRetentionDays)))
        {
            return LinkedDeviceIntakeOutcome.TooOld;
        }

        if (message.IsFromBot && !account.IncludeBotMessages)
        {
            return LinkedDeviceIntakeOutcome.DroppedByRule;
        }

        if (await messages.FindRefAsync(account.Id, message.ExternalId, cancellationToken) is not null)
        {
            return LinkedDeviceIntakeOutcome.Duplicate;
        }

        var noteLanguage = (await settings.GetAsync(cancellationToken)).NoteLanguage;
        var messageRef = NewRef(account, message, message.Subject, readWithoutAi: true, ServiceVerdict.None);
        messageRef.State = ProcessingState.Distilled;
        var preview = account.NotifyPreviewEnabled && notice == NoteNotice.None ? PreviewOf(message) : null;
        var notifyOnly = NotifyOnlyNoteFactory.Create(messageRef, noteLanguage, preview, notice == NoteNotice.DisappearingOrViewOnce);
        var note = NewNote(messageRef, notifyOnly.Note, notifyOnly.GistKind, null);
        note.Notice = notice;
        return await messages.AddNotifiedRefAsync(messageRef, note, cancellationToken) switch
        {
            NotifiedRefWrite.Added => LinkedDeviceIntakeOutcome.Stored,
            NotifiedRefWrite.Duplicate => LinkedDeviceIntakeOutcome.Duplicate,
            _ => LinkedDeviceIntakeOutcome.AccountGone,
        };
    }

    /// <summary>
    /// Removes the preview of a noted linked-device message whose sender deleted it for everyone (design S7): its gist becomes the
    /// fixed sentence of its context and its notice "deleted by the sender".
    /// </summary>
    /// <returns>False when the account is gone or no such note exists</returns>
    internal async Task<bool> MarkDeletedBySenderAsync(SourceAccount account, string externalId, CancellationToken cancellationToken)
    {
        if (!await RefreshAsync(account, cancellationToken)
            || await messages.FindRefAsync(account.Id, externalId, cancellationToken) is not { } messageRef)
        {
            return false;
        }

        var noteLanguage = (await settings.GetAsync(cancellationToken)).NoteLanguage;
        var template = NotifyOnlyNoteFactory.Create(messageRef, noteLanguage, null).Note.Gist;
        return await messages.MarkNoteDeletedBySenderAsync(
            account.Id, externalId, TextSanitizer.Clean(template, FieldLimits.GistLength, allowLineBreaks: true), cancellationToken);
    }

    /// <summary>
    /// Writes the warning note of a reference whose stored verdict is Failed (design D17): fixed texts in the note language, no model,
    /// no token, no expected action, no deadline. It runs before the bulk check and every LLM gate, so no model and a budget of 0
    /// never block it; it uses an attempt only when storing fails.
    /// </summary>
    private async Task<MessageStep> WarnAsync(MessageRef messageRef, SourceMessage message, PipelineCounters counters, CancellationToken cancellationToken)
    {
        var noteLanguage = (await settings.GetAsync(cancellationToken)).NoteLanguage;
        messageRef.State = ProcessingState.Distilled;
        var note = NewNote(messageRef, ServiceWarningNoteFactory.Create(messageRef.ServiceKey, noteLanguage), NoteGistKind.Template, message);
        if (!await TrySaveStateAsync(messageRef, note, cancellationToken))
        {
            return await FailedAttemptStepAsync(messageRef, counters, cancellationToken);
        }

        counters.ServiceWarnings++;
        return MessageStep.Passed;
    }

    /// <summary>
    /// The service verdict of a new mail reference, decided once from the facts the reader took and the provider row of the account's
    /// IMAP host; None for a chat message, an account that is not a mailbox and a message without facts.
    /// </summary>
    private ServiceVerdict VerdictOf(SourceAccount account, SourceMessage message) =>
        SourceAccountKinds.IsMailbox(account) && message.ChatContext is null && message.Authentication is { } facts
            ? ServiceAuthenticityRule.Decide(TrustedVerdictProviders.Find(_verdictProviders, account.Host, account.UserName), facts)
            : ServiceVerdict.None;

    private static NoteGist? PreviewOf(SourceMessage message)
    {
        var preview = NotifyPreview.Build(message.BodyText);
        if (preview.Length > 0)
        {
            return new NoteGist(preview, NoteGistKind.Preview);
        }

        return message.ContentLabel is null ? null : new NoteGist(message.ContentLabel, NoteGistKind.ContentLabel);
    }

    internal async Task<bool> CanDistillAsync(ConfiguredLlm? llm, PipelineCounters counters, CancellationToken cancellationToken) =>
        llm is not null && !counters.ProviderDown && !await IsBudgetUsedUpAsync(cancellationToken);

    /// <summary>
    /// Distills a waiting chat message read again from its source. Whether a bot or an app sent it is the one stored on the reference
    /// at capture (<see cref="MessageRef.SenderIsBot"/>), not what the re-read's lookup says, so the prompt never contradicts the note.
    /// </summary>
    /// <returns>False when the budget is used up or the provider is down, so no further message should be distilled in this pass</returns>
    internal async Task<bool> DistillStoredChatAsync(
        SourceAccount account, MessageRef messageRef, SourceMessage message, ConfiguredLlm llm, PipelineCounters counters,
        CancellationToken cancellationToken)
    {
        var asStored = message with { IsFromBot = messageRef.SenderIsBot };
        switch (await DistillAndStoreAsync(account, messageRef, asStored, llm, counters, cancellationToken))
        {
            case DistillStep.Distilled:
                counters.Distilled++;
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

    internal async Task MarkChatGoneAsync(MessageRef messageRef, PipelineCounters counters, CancellationToken cancellationToken)
    {
        messageRef.State = ProcessingState.Failed;
        await messages.SaveStateAsync(messageRef, null, cancellationToken);
        counters.Failed++;
        logger.LogWarning("Waiting chat message {MessageRefId} is gone at its source", messageRef.Id);
    }

    internal async Task<DistillStep> DistillAndStoreAsync(
        SourceAccount account, MessageRef messageRef, SourceMessage message, ConfiguredLlm llm, PipelineCounters counters,
        CancellationToken cancellationToken)
    {
        if (!AiExclusionGuard.IsAllowed(account, messageRef))
        {
            await MarkRefusedByAiExclusionAsync(messageRef, counters, cancellationToken);
            return DistillStep.AttemptsExhausted;
        }

        if (await IsBudgetUsedUpAsync(cancellationToken))
        {
            return DistillStep.BudgetUsedUp;
        }

        var effective = await settings.GetAsync(cancellationToken);
        var (allowedMessage, aiExcluded) = await WithoutExcludedContextAsync(account, WithoutBotContext(account, message), cancellationToken);

        DistillOutcome outcome;
        try
        {
            outcome = await distiller.DistillAsync(
                llm, account, messageRef, allowedMessage, effective.NoteLanguage, effective.BriefingSentence, aiExcluded, cancellationToken);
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

        await RecordUsageAsync(messageRef, outcome.InputTokens, outcome.OutputTokens, counters);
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
        if (!await TrySaveStateAsync(messageRef, NewNote(messageRef, outcome.Note, NoteGistKind.Summary, message), cancellationToken))
        {
            return await AttemptStepAsync(messageRef, counters, cancellationToken);
        }

        return DistillStep.Distilled;
    }

    internal async Task<BulkDecision> PreCheckBulkAsync(
        SourceAccount account, MessageRef messageRef, SourceMessage message, ConfiguredLlm? llm, PipelineCounters counters,
        CancellationToken cancellationToken)
    {
        if (!AiExclusionGuard.IsAllowed(account, messageRef))
        {
            return BulkDecision.Refused;
        }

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

        await RecordUsageAsync(messageRef, outcome.InputTokens, outcome.OutputTokens, counters);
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

    /// <summary>
    /// The day's stored usage plus the tokens of this process whose usage could not be stored
    /// (<see cref="UsageRecordingBreaker.UnwrittenTokens"/>), against the daily budget.
    /// </summary>
    internal async Task<bool> IsBudgetUsedUpAsync(CancellationToken cancellationToken) =>
        DailyTokenBudgetRule.IsUsedUp(
            await usage.GetTotalTokensAsync(clock.Today, cancellationToken),
            breaker.UnwrittenTokens(clock.Today),
            (await settings.GetAsync(cancellationToken)).DailyTokenBudget);

    /// <summary>
    /// The probe at the start of a pass, made only when <see cref="UsageRecordingBreaker.NeedsProbe"/>: it writes the tally of each day
    /// to that day's usage row (the tokens of calls whose usage could not be stored), or, with an empty tally, adds 0 tokens to today's
    /// row. Each is one real database write (the usage write always sends its statement, also for 0 tokens) and never a model call. A
    /// write that succeeds opens the gate and takes its tokens out of the tally; a failure leaves the tally and the gate as they were.
    /// The probe never ends the pass: a refused write (<see cref="UsageStorageException"/>) and any other exception except the
    /// cancellation of the pass are logged by type, counted nowhere and leave the gate as it is, so that every account is still read
    /// (a NotifyOnly account needs no model). Then the counters of the pass take the gate's state.
    /// </summary>
    internal async Task ProbeUsageAsync(PipelineCounters counters, CancellationToken cancellationToken)
    {
        if (breaker.NeedsProbe)
        {
            var unwritten = breaker.Unwritten();
            var writes = unwritten.Count == 0 ? [new UnwrittenUsage(clock.Today, 0, 0)] : unwritten;
            try
            {
                foreach (var write in writes)
                {
                    await usage.AddAsync(write.Day, write.InputTokens, write.OutputTokens, cancellationToken);
                    breaker.RecordSucceededWrite(write);
                }
            }
            catch (UsageStorageException exception)
            {
                logger.LogWarning(
                    "The token usage could not be stored at the start of the pass ({ExceptionType})", exception.InnerException?.GetType().Name);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(
                    "The probe write of the token usage at the start of the pass failed ({ExceptionType})", exception.GetType().Name);
            }
        }

        CloseGateWhenTripped(counters);
    }

    /// <summary>
    /// Stores the usage of a model call that was made. When the database refuses it, the tokens go into the breaker's tally and the
    /// failure counts toward closing the model gate; the gate closes for the rest of this pass as soon as the breaker trips. A refusal
    /// that is a known infrastructure failure (<see cref="MailFailureClassifier"/>) is swallowed here, so the caller goes on and the
    /// paid result (note or verdict) is stored; a refusal that counts against the mail (PostgreSQL class 22 or 23) leaves, as before.
    /// The write is never cancelled: a call that was made is paid for, also when the pass is cancelled meanwhile.
    /// </summary>
    private async Task RecordUsageAsync(MessageRef messageRef, int inputTokens, int outputTokens, PipelineCounters counters)
    {
        try
        {
            await usage.AddAsync(clock.Today, inputTokens, outputTokens, CancellationToken.None);
            breaker.RecordSucceededWrite();
        }
        catch (UsageStorageException exception)
        {
            breaker.RecordFailedWrite(clock.Today, inputTokens, outputTokens);
            logger.LogWarning(
                "The token usage of message {MessageRefId} could not be stored ({ExceptionType}); its {Tokens} tokens are counted in memory",
                messageRef.Id, exception.InnerException?.GetType().Name, inputTokens + outputTokens);
            CloseGateWhenTripped(counters);
            if (MailFailureClassifier.CountsAgainstMail(exception))
            {
                throw;
            }
        }
    }

    private void CloseGateWhenTripped(PipelineCounters counters)
    {
        if (!breaker.GateClosed || counters.ModelGateCause is not null)
        {
            return;
        }

        counters.ProviderDown = true;
        counters.ModelGateCause = ModelGateCauses.UsageNotRecordable;
        logger.LogError(
            "The token usage could not be stored {Failures} times in a row; no model call is made until a usage write succeeds",
            PipelineDefaults.FailedUsageWritesBeforeModelGateCloses);
    }

    internal async Task MarkRefusedByAiExclusionAsync(MessageRef messageRef, PipelineCounters counters, CancellationToken cancellationToken)
    {
        logger.LogError(
            "Message {MessageRefId} was handed to a model-facing component although it may not reach a model; it is marked failed",
            messageRef.Id);
        messageRef.State = ProcessingState.Failed;
        MessageIdRetention.ForgetWhenNoNoteCanFollow(messageRef);
        counters.Failed++;
        await messages.SaveStateAsync(messageRef, null, cancellationToken);
    }

    /// <summary>
    /// A Telegram message without text (a photo, a voice message, a sticker) has nothing for a model to summarise: it gets its template
    /// note with the content label, like a message read in notify-only mode, and is never sent.
    /// </summary>
    private static bool HasNoTextToDistill(SourceMessage message) =>
        message.Platform == MessagePlatform.Telegram && string.IsNullOrWhiteSpace(message.BodyText);

    internal async Task<bool> RegisterFailedAttemptAsync(
        MessageRef messageRef, PipelineCounters counters, CancellationToken cancellationToken)
    {
        messageRef.Attempts++;
        var exhausted = messageRef.Attempts >= PipelineDefaults.MaxMessageAttempts;
        if (exhausted)
        {
            messageRef.State = ProcessingState.Failed;
            MessageIdRetention.ForgetWhenNoNoteCanFollow(messageRef);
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

    private static SourceMessage WithoutBotContext(SourceAccount account, SourceMessage message) =>
        account.IncludeBotMessages || message.Context is not { Count: > 0 } context || !context.Any(line => line.IsFromBot)
            ? message
            : message with { Context = context.Where(line => !line.IsFromBot).ToList() };

    private async Task<(SourceMessage Message, IReadOnlySet<string> AiExcluded)> WithoutExcludedContextAsync(
        SourceAccount account, SourceMessage message, CancellationToken cancellationToken)
    {
        if (message.Context is not { Count: > 0 } context)
        {
            return (message, NoExcludedIds);
        }

        var floorUtc = RetentionFloor.Of(clock.UtcNow, PipelineDefaults.NoteRetentionDays);
        var young = context
            .Where(line => line.TryGetSentUtc(out var sentUtc) && !RetentionFloor.IsTooOld(sentUtc, floorUtc))
            .ToList();
        var excluded = await messages.ListAiExcludedExternalIdsAsync(
            account.Id, young.Select(line => line.ExternalId).ToList(), cancellationToken);
        var kept = young.Where(line => !excluded.Contains(line.ExternalId)).ToList();
        return kept.Count == context.Count ? (message, excluded) : (message with { Context = kept }, excluded);
    }

    private async Task<string> SubjectOfAsync(SourceMessage message, CancellationToken cancellationToken) =>
        message.ChatContext == ChatContext.GroupMessage
            ? ChatNoteTextSelector.For((await settings.GetAsync(cancellationToken)).NoteLanguage).GroupMessageLabel
            : message.Subject;

    /// <summary>
    /// The reference of a mail skipped after failed passes, built from the mail's header data cleaned as for any mail, already failed:
    /// the platform is the mail's own when the account may carry it and the mail was not judged forged, otherwise
    /// <see cref="MessagePlatform.Mail"/> (a claimed chat platform is not stored). It carries no Message-ID, because it never gets a note (<see cref="MessageIdRetention"/>).
    /// </summary>
    internal MessageRef NewSkippedRef(SourceAccount account, SourceMessage message, string externalId)
    {
        var skipped = NewRef(account, message, message.Subject, readWithoutAi: false, VerdictOf(account, message));
        skipped.ExternalId = externalId;
        skipped.Platform = skipped.ServiceAuthenticity != ServiceAuthenticity.Failed
            && SourceAccountKinds.PlatformsOf(account) is { } platforms && platforms.Contains(message.Platform)
            ? message.Platform
            : MessagePlatform.Mail;
        skipped.State = ProcessingState.Failed;
        skipped.Attempts = PipelineDefaults.MaxFailedPassesPerMail;
        skipped.FailureReason = MessageFailureReason.SkippedAfterFailedPasses;
        MessageIdRetention.ForgetWhenNoNoteCanFollow(skipped);
        return skipped;
    }

    /// <summary>
    /// The pending reference of a message; a mail judged forged is stored as plain mail, never with a platform label.
    /// </summary>
    private MessageRef NewRef(SourceAccount account, SourceMessage message, string subject, bool readWithoutAi, ServiceVerdict verdict) => new()
    {
        Id = Guid.NewGuid(),
        SourceAccountId = account.Id,
        ExternalId = message.ExternalId,
        Platform = verdict.Authenticity == ServiceAuthenticity.Failed ? MessagePlatform.Mail : message.Platform,
        SenderName = TextSanitizer.Clean(message.SenderName, FieldLimits.NameLength, allowLineBreaks: false),
        SenderAddress = TextSanitizer.Clean(message.SenderAddress, FieldLimits.HostLength, allowLineBreaks: false),
        Subject = TextSanitizer.Clean(subject, FieldLimits.SubjectLength, allowLineBreaks: false),
        ReceivedUtc = message.ReceivedUtc,
        State = ProcessingState.Pending,
        CreatedUtc = clock.UtcNow,
        ChatContext = message.ChatContext,
        ExcludedFromAi = readWithoutAi
            || SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode) == SourceProcessingMode.NotifyOnly,
        ChatThreadTs = message.ThreadTs is { } threadTs && ChatMessageId.IsTimestamp(threadTs) ? threadTs : null,
        SenderIsBot = message.IsFromBot,
        InternetMessageId = message.ChatContext is null && verdict.Authenticity != ServiceAuthenticity.Failed
            ? InternetMessageIdRule.Normalize(message.InternetMessageId)
            : null,
        ServiceKey = verdict.ServiceKey,
        ServiceAuthenticity = verdict.Authenticity,
    };

    private MessageNote NewNote(MessageRef messageRef, DistilledNote note, NoteGistKind gistKind, SourceMessage? message)
    {
        var created = new MessageNote
        {
            Id = Guid.NewGuid(),
            MessageRefId = messageRef.Id,
            Topic = TextSanitizer.Clean(note.Topic, FieldLimits.TopicLength, allowLineBreaks: false),
            Gist = TextSanitizer.Clean(note.Gist, FieldLimits.GistLength, allowLineBreaks: true),
            ExpectedAction = note.ExpectedAction is null ? null : TextSanitizer.Clean(note.ExpectedAction, FieldLimits.GistLength, allowLineBreaks: true),
            Deadline = note.Deadline,
            Importance = NoteImportanceFloor.Apply(note.Kind, note.Importance, messageRef.ChatContext),
            Kind = note.Kind,
            Reason = TextSanitizer.Clean(note.Reason, FieldLimits.ReasonLength, allowLineBreaks: false),
            Briefing = gistKind == NoteGistKind.Summary && note.Briefing is not null
                ? TextSanitizer.Clean(note.Briefing, FieldLimits.BriefingLength, allowLineBreaks: false)
                : null,
            Language = TextSanitizer.Clean(note.Language, FieldLimits.LanguageLength, allowLineBreaks: false),
            CreatedUtc = clock.UtcNow,
            ExpiresUtc = clock.UtcNow.AddDays(PipelineDefaults.NoteRetentionDays),
            WithoutAi = gistKind != NoteGistKind.Summary,
            GistKind = gistKind,
        };
        var readState = message?.ReadStateAtCapture ?? SourceReadState.Unknown;
        if (readState != SourceReadState.Unknown)
        {
            created.SourceReadState = readState;
            created.SourceReadUtc = readState == SourceReadState.Unread ? null : created.CreatedUtc;
            created.SourceCheckedUtc = created.CreatedUtc;
        }

        created.SourceAnswered = message?.AnsweredAtCapture ?? false;
        return created;
    }
}
