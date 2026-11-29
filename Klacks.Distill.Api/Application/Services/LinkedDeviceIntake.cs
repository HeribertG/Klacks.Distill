// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Handles one <c>message</c> or <c>revoked</c> line of a helper (design D5) in its own DI scope. In this order: the domain rules
/// (<see cref="LinkedDeviceMessageRules"/>; a break is Invalid and is logged by its fault code only); a disappearing, view-once or
/// restricted message loses any text (a preview there is a protocol fault, logged as <c>forbiddenPreview</c>); the account lock with a
/// wait of <see cref="LinkedDeviceDefaults.IntakeLockWaitSeconds"/> (not got in time: AccountGone, the delete or re-link holding it
/// owns the account now); the account read again and its network compared with the helper's (another network: Invalid, logged as
/// <c>networkMismatch</c>, nothing stored); then <see cref="MessageProcessor.NotifyLinkedDeviceAsync"/>, which passes over a message
/// at or before the retention floor (TooOld) before any lookup or write. The whole line is bounded by
/// <see cref="LinkedDeviceDefaults.IntakeDeadlineSeconds"/> on the injected time provider, below the helper's 30-second ack deadline.
/// When the write throws (also a cancelled commit), the note is looked for with a fresh query: found means Stored (the commit
/// happened, its answer was lost), otherwise StorageFailed. The caller acknowledges Stored, Duplicate, DroppedByRule and TooOld and
/// nothing else. No model component is ever called (the processor's NotifyOnly path has none). Log lines carry the account id, the
/// sequence number and fixed codes; never text, names, labels or keys.
/// </summary>
/// <param name="accounts">Reads the account again</param>
/// <param name="messages">References and notes</param>
/// <param name="usage">Unused by this path; required by the shared processor</param>
/// <param name="distiller">Unused by this path; required by the shared processor</param>
/// <param name="bulkChecker">Unused by this path; required by the shared processor</param>
/// <param name="clock">"Now" for new rows and the retention floor</param>
/// <param name="settings">The note language</param>
/// <param name="breaker">Unused by this path; required by the shared processor (the process-wide usage tally)</param>
/// <param name="accountLock">The account's lock, shared with delete and re-link</param>
/// <param name="timeProvider">Measures the deadline and the lock wait</param>
/// <param name="logger">Logs codes</param>
public sealed class LinkedDeviceIntake(
    ISourceAccountRepository accounts,
    IMessageRepository messages,
    ILlmUsageRepository usage,
    IMessageDistiller distiller,
    IBulkRelevanceChecker bulkChecker,
    IDistillClock clock,
    IDistillSettingsProvider settings,
    UsageRecordingBreaker breaker,
    ILinkedDeviceLock accountLock,
    TimeProvider timeProvider,
    ILogger<LinkedDeviceIntake> logger)
{
    private readonly MessageProcessor _processor =
        new(accounts, messages, usage, distiller, bulkChecker, clock, settings, breaker, logger);

    public async Task<LinkedDeviceIntakeOutcome> HandleAsync(
        Guid accountId, HelperNetwork network, LinkedDeviceMessage line, CancellationToken cancellationToken)
    {
        if (LinkedDeviceMessageRules.Check(network, line) is { } fault)
        {
            logger.LogWarning("Helper line {Seq} of account {AccountId} refused: {Code}", line.Seq, accountId, fault);
            return LinkedDeviceIntakeOutcome.Invalid;
        }

        var message = LinkedDeviceMessageRules.WithoutForbiddenPreview(line, out _);
        if (line.PreviewText is not null && message.PreviewText is null)
        {
            logger.LogWarning(
                "Helper line {Seq} of account {AccountId}: {Code}", line.Seq, accountId, HelperFaultCodes.ForbiddenPreview);
        }

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(LinkedDeviceDefaults.IntakeDeadlineSeconds), timeProvider);
        using var bounded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        IDisposable? lease;
        try
        {
            lease = await accountLock.TryAcquireAsync(
                accountId, TimeSpan.FromSeconds(LinkedDeviceDefaults.IntakeLockWaitSeconds), bounded.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return LinkedDeviceIntakeOutcome.StorageFailed;
        }

        if (lease is null)
        {
            logger.LogWarning("Helper line {Seq} of account {AccountId} found the account locked", line.Seq, accountId);
            return LinkedDeviceIntakeOutcome.AccountGone;
        }

        using (lease)
        {
            return await StoreAsync(accountId, network, line.Seq, message, LinkedDeviceMessageRules.NoticeOf(line), bounded.Token, cancellationToken);
        }
    }

    /// <returns>True when a noted message lost its preview; false (logged as <c>revokedUnknown</c>) for an unknown or malformed id</returns>
    public async Task<bool> RevokeAsync(Guid accountId, HelperNetwork network, string externalId, CancellationToken cancellationToken)
    {
        if (!LinkedDeviceMessageId.IsValid(network, externalId))
        {
            logger.LogWarning("Helper of account {AccountId}: {Code}", accountId, HelperFaultCodes.RevokedUnknown);
            return false;
        }

        var lease = await accountLock.TryAcquireAsync(
            accountId, TimeSpan.FromSeconds(LinkedDeviceDefaults.IntakeLockWaitSeconds), cancellationToken);
        if (lease is null)
        {
            return false;
        }

        using (lease)
        {
            var account = await accounts.FindAsync(accountId, cancellationToken);
            var marked = account is not null && SourceAccountKinds.NetworkOf(account) == network
                && await _processor.MarkDeletedBySenderAsync(account, externalId, cancellationToken);
            if (!marked)
            {
                logger.LogWarning("Helper of account {AccountId}: {Code}", accountId, HelperFaultCodes.RevokedUnknown);
            }

            return marked;
        }
    }

    private async Task<LinkedDeviceIntakeOutcome> StoreAsync(
        Guid accountId, HelperNetwork network, long seq, LinkedDeviceMessage message, NoteNotice notice, CancellationToken bounded,
        CancellationToken caller)
    {
        try
        {
            var account = await accounts.FindAsync(accountId, bounded);
            if (account is null || !SourceAccountKinds.IsLinkedDevice(account))
            {
                return LinkedDeviceIntakeOutcome.AccountGone;
            }

            if (SourceAccountKinds.NetworkOf(account) != network)
            {
                logger.LogWarning(
                    "Helper line {Seq} of account {AccountId} refused: {Code}", seq, accountId, HelperFaultCodes.NetworkMismatch);
                return LinkedDeviceIntakeOutcome.Invalid;
            }

            return await _processor.NotifyLinkedDeviceAsync(account, ToSourceMessage(network, message), notice, bounded);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !caller.IsCancellationRequested)
        {
            messages.DiscardUnsavedChanges();
            var stored = await messages.HasNoteAsync(accountId, message.ExternalId, CancellationToken.None);
            logger.LogWarning(
                "Helper line {Seq} of account {AccountId} hit {ExceptionType}; stored: {Stored}",
                seq, accountId, exception.GetType().Name, stored);
            return stored ? LinkedDeviceIntakeOutcome.Stored : LinkedDeviceIntakeOutcome.StorageFailed;
        }
    }

    private static SourceMessage ToSourceMessage(HelperNetwork network, LinkedDeviceMessage message) => new(
        0, message.ExternalId, message.SenderName, message.SenderKey, message.ChatLabel, message.ReceivedUtc,
        message.PreviewText ?? string.Empty, false, LinkedDeviceNetworks.PlatformOf(network), message.Context,
        ContentLabel: message.ContentLabel, IsFromBot: message.SenderIsBot);
}
