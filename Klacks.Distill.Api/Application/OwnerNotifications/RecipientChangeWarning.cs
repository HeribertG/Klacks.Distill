// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// Warns the current recipient before the bot or the chat of the owner's notifications is replaced or removed (or, in the local mode,
/// before the switch is turned off), so a fresh session can neither silence the alert of its own sign-in nor send later alerts elsewhere
/// unseen. When a recipient is stored it writes the change to the sign-in log, detects the new alerts and sends them through
/// <see cref="OwnerNotificationDispatcher.WarnBeforeRecipientChangeAsync"/>, while the old bot and chat are still stored. Detection and
/// sending run in separate tries and share one time budget of <see cref="SecurityAlertRules.RecipientWarningSeconds"/> seconds. The change
/// is fail-open on purpose: a revoked or broken bot must stay replaceable, so a warning that cannot be delivered never stops it; it is
/// logged as a warning and the alerts stay open (they go when a recipient is paired again).
/// </summary>
/// <param name="settings">The stored bot, chat and switch</param>
/// <param name="deployment">Whether the installation runs in the internet mode (there the switch cannot silence security alerts)</param>
/// <param name="recorder">Writes the change to the sign-in log</param>
/// <param name="detector">Turns the new log rows into alerts</param>
/// <param name="dispatcher">Sends the alerts to the recipient still stored</param>
/// <param name="time">Starts the time budget</param>
/// <param name="logger">Logs a failed step by exception type and a change the old recipient was not told about</param>
public sealed class RecipientChangeWarning(
    IOwnerNotificationSettingsRepository settings,
    IOptions<DeploymentOptions> deployment,
    SignInEventRecorder recorder,
    SecurityAlertDetector detector,
    OwnerNotificationDispatcher dispatcher,
    TimeProvider time,
    ILogger<RecipientChangeWarning> logger) : IRecipientChangeWarning
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(SecurityAlertRules.RecipientWarningSeconds);

    public async Task WarnAsync(SignInEventKind kind, SignInDevice device, CancellationToken cancellationToken)
    {
        if (!OwnerNotificationReadiness.HasRecipient(await settings.GetAsync(cancellationToken)))
        {
            return;
        }

        await recorder.RecordAsync(kind, SignInEventOutcome.Succeeded, null, device, null);
        var deadline = time.GetUtcNow() + Budget;
        using var limit = new CancellationTokenSource(Budget, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            await detector.DetectAsync(linked.Token);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Detecting the alerts before a recipient change failed ({ExceptionType})", exception.GetType().Name);
        }

        var told = false;
        try
        {
            told = await dispatcher.WarnBeforeRecipientChangeAsync(deadline, linked.Token);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Warning the old notification recipient failed ({ExceptionType})", exception.GetType().Name);
        }

        if (!told)
        {
            logger.LogWarning("The notification recipient is changed without the old recipient being told ({Kind})", kind);
        }
    }

    public async Task WarnBeforeSwitchOffAsync(SignInDevice device, CancellationToken cancellationToken)
    {
        if (deployment.Value.IsInternet || !(await settings.GetAsync(cancellationToken)).TelegramEnabled)
        {
            return;
        }

        await WarnAsync(SignInEventKind.NotificationRecipientRemoved, device, cancellationToken);
    }
}
