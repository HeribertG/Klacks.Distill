// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one place that builds the rows of the sign-in log (login design §9) and, except for the reminders (written by the pending
/// changes together with their mark, <see cref="RecoveryReminderWriter"/>), writes them: a row holds the moment, the kind and outcome from closed lists, the
/// sign-in method when one applies, the client address and the device as <see cref="SignInDevice"/> carries them, and the session the
/// step concerns. Nothing else reaches a row, so no password, code, token or User-Agent can. A failed attempt that locked a counter adds
/// one lock row per locked scope. The write does not depend on the caller's cancellation, and a failing write is logged by the type of
/// its exception and never fails the step it records. The security alerts (delivery L10) read the log itself, not this class, so a row the reset
/// script writes straight into the database is reported too.
/// </summary>
/// <param name="repository">Stores the rows</param>
/// <param name="time">The moment of a row</param>
/// <param name="logger">Receives the type of an exception of a failed write</param>
public sealed class SignInEventRecorder(ISignInEventRepository repository, TimeProvider time, ILogger<SignInEventRecorder> logger)
{
    /// <param name="kind">What happened</param>
    /// <param name="outcome">How it ended</param>
    /// <param name="method">The sign-in method, when one applies</param>
    /// <param name="device">The device and address of the request</param>
    /// <param name="sessionId">The session the step concerns, when there is one</param>
    /// <param name="effectiveUtc">From when an announced change may be done (announcements and reminders only)</param>
    public async Task RecordAsync(
        SignInEventKind kind,
        SignInEventOutcome outcome,
        OwnerAuthMethod? method,
        SignInDevice device,
        Guid? sessionId,
        DateTime? effectiveUtc = null)
    {
        try
        {
            await repository.AddAsync(Row(kind, outcome, method, device, sessionId, effectiveUtc), CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning("A sign-in event could not be written to the sign-in log ({ExceptionType})", exception.GetType().Name);
        }
    }

    /// <summary>Builds a row without writing it, for a caller that writes it inside its own transaction (the reminders).</summary>
    /// <param name="kind">What happened</param>
    /// <param name="outcome">How it ended</param>
    /// <param name="method">The sign-in method, when one applies</param>
    /// <param name="device">The device and address of the request</param>
    /// <param name="sessionId">The session the step concerns, when there is one</param>
    /// <param name="effectiveUtc">From when an announced change may be done (announcements and reminders only)</param>
    public SignInEvent Row(
        SignInEventKind kind,
        SignInEventOutcome outcome,
        OwnerAuthMethod? method,
        SignInDevice device,
        Guid? sessionId,
        DateTime? effectiveUtc = null) => new()
    {
        Id = Guid.NewGuid(),
        OccurredUtc = time.GetUtcNow().UtcDateTime,
        Kind = kind,
        Outcome = outcome,
        Method = method,
        Ip = device.Ip,
        DevicePlatform = device.Platform,
        DeviceBrowser = device.Browser,
        SessionId = sessionId,
        EffectiveUtc = effectiveUtc,
    };

    /// <summary>Records a failed attempt that was counted by the brake, and one lock row for every scope it locked.</summary>
    /// <param name="kind">What was attempted</param>
    /// <param name="method">The sign-in method of the attempt</param>
    /// <param name="device">The device and address of the request</param>
    /// <param name="sessionId">The session the attempt concerns, when there is one</param>
    /// <param name="reservation">The reservation of the attempt</param>
    public async Task RecordFailureAsync(
        SignInEventKind kind, OwnerAuthMethod? method, SignInDevice device, Guid? sessionId, AuthThrottleReservation reservation)
    {
        await RecordAsync(kind, SignInEventOutcome.Failed, method, device, sessionId);
        foreach (var scope in reservation.LockedScopes)
        {
            await RecordAsync(LockKind(scope), SignInEventOutcome.Failed, method, device, sessionId);
        }
    }

    private static SignInEventKind LockKind(AuthThrottleScope scope) => scope switch
    {
        AuthThrottleScope.Address => SignInEventKind.AddressLocked,
        AuthThrottleScope.PasswordPath => SignInEventKind.PasswordPathLocked,
        AuthThrottleScope.PasswordChange => SignInEventKind.PasswordChangeLocked,
        AuthThrottleScope.RecoveryAddress => SignInEventKind.AddressLocked,
        AuthThrottleScope.RecoveryPath => SignInEventKind.RecoveryPathLocked,
        AuthThrottleScope.StepUp => SignInEventKind.StepUpLocked,
        AuthThrottleScope.PasskeyAddress => SignInEventKind.AddressLocked,
        AuthThrottleScope.CancelAddress => SignInEventKind.AddressLocked,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, null),
    };
}
