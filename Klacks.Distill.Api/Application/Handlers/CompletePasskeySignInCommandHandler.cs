// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Signs the owner in with a passkey (login design §5): <see cref="PasskeyAssertionCheck"/> checks the answer under the brake of the
/// passkey way, which no lock of the password or recovery way touches; on success a new session with the method
/// <see cref="OwnerAuthMethod.Passkey"/> is opened (fresh, and passkey-proved for lifting the locks). The session is opened against the
/// password hash read before the check, so a password change that committed meanwhile wins and nothing is opened. A sign-in that came
/// with a still valid cookie ends that cookie's session. A passkey still in its wait (added in a restricted session) opens a restricted
/// session and cancels nothing; any other passkey cancels the recovery way (<see cref="RecoveryRestrictionCancel"/>).
/// </summary>
/// <param name="owners">Reads the owner row</param>
/// <param name="check">Checks the answer</param>
/// <param name="sessions">Opens the session</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="cancel">Cancels the recovery way after a sign-in with a trusted passkey</param>
/// <param name="time">The moment the trust of the passkey is taken at</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class CompletePasskeySignInCommandHandler(
    IOwnerAccountRepository owners,
    PasskeyAssertionCheck check,
    OwnerSessionIssuer sessions,
    SignInEventRecorder events,
    RecoveryRestrictionCancel cancel,
    TimeProvider time,
    ILogger<CompletePasskeySignInCommandHandler> logger) : IRequestHandler<CompletePasskeySignInCommand, PasskeyOutcome>
{
    public async Task<PasskeyOutcome> Handle(CompletePasskeySignInCommand request, CancellationToken cancellationToken)
    {
        var owner = await owners.FindAsync(cancellationToken);
        if (owner is null)
        {
            return new PasskeyOutcome(PasskeyResult.SetupRequired);
        }

        var (passkey, refusal) = await check.CheckAsync(
            request.CeremonyId,
            PasskeyCeremonyPurpose.SignIn,
            null,
            request.Assertion,
            SignInEventKind.SignIn,
            request.Device,
            cancellationToken);
        if (passkey is null)
        {
            return refusal!;
        }

        var trusted = passkey.IsTrustedAt(time.GetUtcNow().UtcDateTime);
        var opened = await sessions.OpenAsync(
            owner.PasswordHash, OwnerAuthMethod.Passkey, request.Device, request.ReplacedSessionId, !trusted, cancellationToken);
        if (opened is null)
        {
            logger.LogWarning("Owner sign-in by passkey refused: the owner changed meanwhile, or no place is free for a restricted session");
            await events.RecordAsync(SignInEventKind.SignIn, SignInEventOutcome.Failed, OwnerAuthMethod.Passkey, request.Device, null);
            return new PasskeyOutcome(PasskeyResult.Refused);
        }

        logger.LogInformation("Owner signed in ({Method})", OwnerAuthMethod.Passkey);
        await events.RecordAsync(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, request.Device, opened.Id);
        if (trusted)
        {
            await cancel.CancelAsync(OwnerAuthMethod.Passkey, request.Device, opened.Id, cancellationToken);
        }

        return new PasskeyOutcome(PasskeyResult.Done, SessionToken: opened.PlainToken);
    }
}
