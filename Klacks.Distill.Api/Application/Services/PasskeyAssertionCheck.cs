// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one check of a passkey assertion (sign-in and step-up, login design §5, §7.2): the attempt is counted on the address counter of
/// the passkey way before anything is checked (<see cref="AuthThrottleCounters.ForPasskey"/>; no lock of the password, recovery or
/// step-up way touches it), a locked counter refuses it. Then the ceremony is taken from the store (used once; the challenge of a refused
/// anonymous sign-in is given back, so only answers that passed are remembered against a replay), must
/// have the expected purpose and, for a step-up, the asking session; the named passkey must exist, the relying party must accept the
/// answer (challenge, origin, host, user presence and verification, signature), the signature counter must grow
/// (<see cref="PasskeyRules.IsSignCountAcceptable"/>), and the new counter and last use are stored by a conditional update. A refusal is
/// logged by kind and written to the sign-in log with the method <see cref="OwnerAuthMethod.Passkey"/>; a success clears the counter.
/// </summary>
/// <param name="ceremonies">Hands out the waiting ceremony once</param>
/// <param name="relyingParty">Checks the answer</param>
/// <param name="passkeys">Finds the passkey and stores its use</param>
/// <param name="throttle">The persistent brake</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="time">The moment of the attempt</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class PasskeyAssertionCheck(
    IPasskeyCeremonyStore ceremonies,
    IPasskeyRelyingParty relyingParty,
    IOwnerPasskeyRepository passkeys,
    IAuthThrottleRepository throttle,
    SignInEventRecorder events,
    TimeProvider time,
    ILogger<PasskeyAssertionCheck> logger)
{
    /// <param name="ceremonyId">The ceremony id from the cookie; null when the request carried none</param>
    /// <param name="purpose">Sign-in or step-up</param>
    /// <param name="sessionId">The asking session of a step-up; null for a sign-in</param>
    /// <param name="assertion">The browser's answer</param>
    /// <param name="kind">The sign-in log kind of a refused attempt</param>
    /// <param name="device">The device and address of the request</param>
    /// <returns>The passkey that signed when the check passed; otherwise the refusal (<see cref="PasskeyResult.Locked"/> or
    /// <see cref="PasskeyResult.Refused"/>)</returns>
    public async Task<(OwnerPasskey? Passkey, PasskeyOutcome? Refusal)> CheckAsync(
        string? ceremonyId,
        PasskeyCeremonyPurpose purpose,
        Guid? sessionId,
        JsonElement assertion,
        SignInEventKind kind,
        SignInDevice device,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var counters = AuthThrottleCounters.ForPasskey(device.Ip);
        var reservation = await throttle.ReserveAsync(counters, now, cancellationToken);
        if (reservation.RetryAfter is { } retryAfter)
        {
            logger.LogWarning("Passkey {Purpose} refused: locked after too many failed attempts", purpose);
            return (null, new PasskeyOutcome(PasskeyResult.Locked, retryAfter));
        }

        var ceremony = ceremonies.TakeFor(ceremonyId, purpose, sessionId, now);
        var passkey = await MatchAsync(ceremony, assertion, now, cancellationToken);
        if (passkey is null)
        {
            if (ceremony is not null)
            {
                ceremonies.Release(ceremony);
            }

            logger.LogWarning("Passkey {Purpose} refused: the answer did not pass", purpose);
            await events.RecordFailureAsync(kind, OwnerAuthMethod.Passkey, device, sessionId, reservation);
            return (null, new PasskeyOutcome(PasskeyResult.Refused));
        }

        await throttle.ClearAsync(counters, cancellationToken);
        return (passkey, null);
    }

    private async Task<OwnerPasskey?> MatchAsync(
        PendingPasskeyCeremony? ceremony,
        JsonElement assertion,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (ceremony is null
            || relyingParty.ReadCredentialId(assertion) is not { } credentialId
            || await passkeys.FindByCredentialIdAsync(credentialId, cancellationToken) is not { } passkey)
        {
            return null;
        }

        var signCount = await relyingParty.VerifyAssertionAsync(ceremony.OptionsJson, assertion, passkey, cancellationToken);
        if (signCount is not { } presented
            || !PasskeyRules.IsSignCountAcceptable(passkey.SignCount, presented)
            || !await passkeys.RecordUseAsync(passkey.Id, passkey.SignCount, presented, now, cancellationToken))
        {
            return null;
        }

        return passkey;
    }
}
