// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Creates the owner on first start, only while none exists. In the internet mode the request must name the one-time setup code,
/// checked after the owner check and before anything is stored; the code is retired once the owner exists; too many wrong codes block
/// the setup for a while. The internet mode also sets up exactly one second factor in the same step (login design §8; owner decision
/// 2026-12-07 "passkey or app"): either the authenticator, named by the enrolment id of the waiting set-up of
/// <see cref="StartSetupTotpEnrolmentCommandHandler"/> and confirmed with a code, or the first passkey, the browser's answer to the setup
/// ceremony of <see cref="StartSetupPasskeyCommandHandler"/> (checked by <see cref="SetupPasskeyRegistrar"/>; only the browser holding the
/// cookie of the latest start can answer it, once). Neither or both is refused before anything is checked. A bad passkey label is refused
/// after the setup code was accepted and before the ceremony is answered: it never counts as a wrong setup code and uses up nothing. The owner row is stored only
/// together with the confirmed second factor and the first recovery codes (one transaction), so an owner without a second factor never
/// exists there, and the first session is signed in with <see cref="OwnerAuthMethod.PasswordTotp"/> or <see cref="OwnerAuthMethod.Passkey"/>
/// (the passkey was just verified with user verification, so the session also counts as passkey-proved). The recovery codes are in the
/// answer, the only time they are shown. A missing set-up or ceremony, a wrong enrolment id, a wrong code or a refused passkey answer
/// store nothing (every attempt with a set-up waiting counts against it, a wrong enrolment id too; a ceremony is used up by any answer).
/// The local mode needs no second factor. The password is hashed before it reaches the repository. A wrong setup code and the finished
/// setup are written to the sign-in log; a blocked code and a setup refused because an owner exists write nothing.
/// </summary>
/// <param name="repository">Stores the owner row</param>
/// <param name="hasher">Hashes the password</param>
/// <param name="clock">Creation time</param>
/// <param name="setupCode">Checks and retires the setup code of the internet mode</param>
/// <param name="pending">The waiting authenticator set-up of the internet mode</param>
/// <param name="secondFactor">Checks the confirming code, protects the secret, makes the recovery codes</param>
/// <param name="passkeys">Checks the first passkey of the setup</param>
/// <param name="sessions">Opens the first session</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class SetupOwnerCommandHandler(
    IOwnerAccountRepository repository,
    IOwnerPasswordHasher hasher,
    IDistillClock clock,
    ISetupCodeGate setupCode,
    IPendingTotpEnrolmentStore pending,
    OwnerSecondFactor secondFactor,
    SetupPasskeyRegistrar passkeys,
    OwnerSessionIssuer sessions,
    SignInEventRecorder events,
    ILogger<SetupOwnerCommandHandler> logger) : IRequestHandler<SetupOwnerCommand, SetupOwnerOutcome>
{
    public async Task<SetupOwnerOutcome> Handle(SetupOwnerCommand request, CancellationToken cancellationToken)
    {
        if (await repository.FindAsync(cancellationToken) is not null)
        {
            logger.LogWarning("Owner setup refused: an owner exists already");
            return new SetupOwnerOutcome(SetupOwnerResult.AlreadyExists, null);
        }

        if (setupCode.IsRequired && !NamesExactlyOneSecondFactor(request))
        {
            return new SetupOwnerOutcome(SetupOwnerResult.SecondFactorMissing, null);
        }

        if (await VerifySetupCodeAsync(request) is { } codeRefusal)
        {
            return codeRefusal;
        }

        var now = clock.UtcNow;
        var owner = new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount,
            PasswordHash = hasher.Hash(request.Password),
            CreatedUtc = now,
            PasswordChangedUtc = now,
        };

        var (refusal, codes, firstPasskey) = setupCode.IsRequired
            ? await ConfirmSecondFactorAsync(request, owner, now, cancellationToken)
            : (null, null, null);
        if (refusal is not null)
        {
            return refusal;
        }

        if (!await repository.TryAddAsync(owner, codes?.Rows ?? [], firstPasskey, cancellationToken))
        {
            logger.LogWarning("Owner setup refused: another setup finished first");
            return new SetupOwnerOutcome(SetupOwnerResult.AlreadyExists, null);
        }

        setupCode.Retire();
        logger.LogInformation("Owner account created");
        var method = MethodOf(owner, firstPasskey);
        var opened = await sessions.OpenAsync(owner.PasswordHash, method, request.Device, null, false, cancellationToken);
        await events.RecordAsync(SignInEventKind.Setup, SignInEventOutcome.Succeeded, method, request.Device, opened?.Id);
        return new SetupOwnerOutcome(SetupOwnerResult.Created, opened?.PlainToken, RecoveryCodes: codes?.Plain);
    }

    private async Task<(SetupOwnerOutcome? Refusal, NewRecoveryCodes? Codes, OwnerPasskey? Passkey)> ConfirmSecondFactorAsync(
        SetupOwnerCommand request, OwnerAccount owner, DateTime now, CancellationToken cancellationToken)
    {
        if (request.Passkey is { } answer)
        {
            if (PasskeyRules.NormalizeLabel(answer.Label) is not { } label)
            {
                return (new SetupOwnerOutcome(SetupOwnerResult.InvalidPasskeyLabel, null), null, null);
            }

            var verdict = await passkeys.RegisterAsync(answer, label, now, cancellationToken);
            if (verdict.Refusal is { } passkeyRefusal)
            {
                logger.LogWarning("Owner setup refused: the passkey was not accepted ({Result})", passkeyRefusal);
                return (new SetupOwnerOutcome(passkeyRefusal, null), null, null);
            }

            return (null, secondFactor.NewRecoveryCodes(now), verdict.Passkey);
        }

        var refusal = ConfirmAuthenticator(request, owner, now);
        return refusal is not null ? (refusal, null, null) : (null, secondFactor.NewRecoveryCodes(now), null);
    }

    private async Task<SetupOwnerOutcome?> VerifySetupCodeAsync(SetupOwnerCommand request)
    {
        if (!setupCode.IsRequired)
        {
            return null;
        }

        var verdict = setupCode.Verify(request.SetupCode);
        if (verdict.Result == SetupCodeCheck.Blocked)
        {
            return new SetupOwnerOutcome(SetupOwnerResult.SetupCodeBlocked, null, verdict.RetryAfter);
        }

        if (verdict.Result != SetupCodeCheck.Accepted)
        {
            await events.RecordAsync(SignInEventKind.Setup, SignInEventOutcome.Failed, null, request.Device, null);
            return new SetupOwnerOutcome(SetupOwnerResult.SetupCodeRefused, null);
        }

        return null;
    }

    private static OwnerAuthMethod MethodOf(OwnerAccount owner, OwnerPasskey? firstPasskey)
    {
        if (owner.HasTotp)
        {
            return OwnerAuthMethod.PasswordTotp;
        }

        return firstPasskey is not null ? OwnerAuthMethod.Passkey : OwnerAuthMethod.Password;
    }

    private static bool NamesExactlyOneSecondFactor(SetupOwnerCommand request)
    {
        var namesAuthenticator = request.EnrolmentId is not null || request.TotpCode is not null;
        var authenticatorComplete = request.EnrolmentId is not null && request.TotpCode is not null;
        return request.Passkey is not null ? !namesAuthenticator : authenticatorComplete;
    }

    private SetupOwnerOutcome? ConfirmAuthenticator(SetupOwnerCommand request, OwnerAccount owner, DateTime now)
    {
        var enrolment = pending.ReserveAttempt(PendingTotpEnrolmentKeys.Setup, now);
        if (enrolment?.EnrolmentId is null
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(enrolment.EnrolmentId), Encoding.ASCII.GetBytes(request.EnrolmentId!)))
        {
            return new SetupOwnerOutcome(SetupOwnerResult.NoPendingEnrolment, null);
        }

        var step = OwnerSecondFactor.MatchPending(enrolment.Base32Secret, request.TotpCode, now);
        if (step is null)
        {
            logger.LogWarning("Owner setup refused: wrong authenticator code");
            return new SetupOwnerOutcome(SetupOwnerResult.TotpRefused, null);
        }

        if (!pending.TryRemove(PendingTotpEnrolmentKeys.Setup, enrolment))
        {
            return new SetupOwnerOutcome(SetupOwnerResult.NoPendingEnrolment, null);
        }

        owner.ProtectedTotpSecret = secondFactor.Protect(enrolment.Base32Secret);
        owner.TotpLastStep = step;
        owner.TotpEnrolledUtc = now;
        return null;
    }
}
