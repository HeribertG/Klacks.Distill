// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.Extensions.Logging;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// Warns the current recipient before the bot or the chat of the owner's notifications is replaced or removed, so a fresh session can
/// neither silence the alert of its own sign-in nor send later alerts elsewhere unseen. When a recipient is stored it writes the change
/// to the sign-in log, then detects and sends the waiting security alerts at once, while the old bot and chat are still stored. A
/// failed or refused delivery never stops the change: the caller applies it afterwards and the alerts stay open (they go when a
/// recipient is paired again).
/// </summary>
/// <param name="settings">The stored bot and chat</param>
/// <param name="recorder">Writes the change to the sign-in log</param>
/// <param name="detector">Turns the new log rows into alerts</param>
/// <param name="dispatcher">Sends the alerts to the recipient still stored</param>
/// <param name="logger">Logs a failed warning by exception type only</param>
public sealed class RecipientChangeWarning(
    IOwnerNotificationSettingsRepository settings,
    SignInEventRecorder recorder,
    SecurityAlertDetector detector,
    OwnerNotificationDispatcher dispatcher,
    ILogger<RecipientChangeWarning> logger) : IRecipientChangeWarning
{
    public async Task WarnAsync(SignInEventKind kind, SignInDevice device, CancellationToken cancellationToken)
    {
        if (!OwnerNotificationReadiness.HasRecipient(await settings.GetAsync(cancellationToken)))
        {
            return;
        }

        await recorder.RecordAsync(kind, SignInEventOutcome.Succeeded, null, device, null);
        try
        {
            await detector.DetectAsync(cancellationToken);
            await dispatcher.DispatchSecurityAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Warning the old notification recipient failed ({ExceptionType})", exception.GetType().Name);
        }
    }
}
