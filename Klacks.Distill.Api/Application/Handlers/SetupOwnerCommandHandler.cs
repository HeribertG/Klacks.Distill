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
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Creates the owner on first start, only while none exists. In the internet mode the request must name the one-time setup code,
/// checked after the owner check and before anything is stored; the code is retired once the owner exists; too many wrong codes block
/// the setup for a while. The internet mode also sets up the authenticator in the same step (login design §8): the request names the
/// waiting set-up of <see cref="StartSetupTotpEnrolmentCommandHandler"/> by its enrolment id and confirms it with a code; the owner row is
/// stored only together with the confirmed authenticator and the first recovery codes (one transaction), so an owner without a second
/// factor never exists there, and the first session is signed in with <see cref="OwnerAuthMethod.PasswordTotp"/>. The recovery codes are
/// in the answer, the only time they are shown. A missing set-up, a wrong enrolment id or a wrong code store nothing (a wrong code counts
/// against the set-up). The local mode needs no authenticator. The password is hashed before it reaches the repository. A wrong setup
/// code and the finished setup are written to the sign-in log; a blocked code and a setup refused because an owner exists write nothing.
/// </summary>
/// <param name="repository">Stores the owner row</param>
/// <param name="hasher">Hashes the password</param>
/// <param name="clock">Creation time</param>
/// <param name="setupCode">Checks and retires the setup code of the internet mode</param>
/// <param name="pending">The waiting authenticator set-up of the internet mode</param>
/// <param name="secondFactor">Checks the confirming code, protects the secret, makes the recovery codes</param>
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

        if (setupCode.IsRequired && (request.EnrolmentId is null || request.TotpCode is null))
        {
            return new SetupOwnerOutcome(SetupOwnerResult.SecondFactorMissing, null);
        }

        if (setupCode.IsRequired)
        {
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
        }

        var now = clock.UtcNow;
        var owner = new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount,
            PasswordHash = hasher.Hash(request.Password),
            CreatedUtc = now,
            PasswordChangedUtc = now,
        };

        NewRecoveryCodes? codes = null;
        if (setupCode.IsRequired)
        {
            var refusal = ConfirmAuthenticator(request, owner, now);
            if (refusal is not null)
            {
                return refusal;
            }

            codes = secondFactor.NewRecoveryCodes(now);
        }

        if (!await repository.TryAddAsync(owner, codes?.Rows ?? [], cancellationToken))
        {
            logger.LogWarning("Owner setup refused: another setup finished first");
            return new SetupOwnerOutcome(SetupOwnerResult.AlreadyExists, null);
        }

        setupCode.Retire();
        logger.LogInformation("Owner account created");
        var method = owner.HasTotp ? OwnerAuthMethod.PasswordTotp : OwnerAuthMethod.Password;
        var opened = await sessions.OpenAsync(owner.PasswordHash, method, request.Device, null, cancellationToken);
        await events.RecordAsync(SignInEventKind.Setup, SignInEventOutcome.Succeeded, method, request.Device, opened?.Id);
        return new SetupOwnerOutcome(SetupOwnerResult.Created, opened?.PlainToken, RecoveryCodes: codes?.Plain);
    }

    private SetupOwnerOutcome? ConfirmAuthenticator(SetupOwnerCommand request, OwnerAccount owner, DateTime now)
    {
        var enrolment = pending.Find(PendingTotpEnrolmentKeys.Setup, now);
        if (enrolment?.EnrolmentId is null
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(enrolment.EnrolmentId), Encoding.ASCII.GetBytes(request.EnrolmentId!)))
        {
            return new SetupOwnerOutcome(SetupOwnerResult.NoPendingEnrolment, null);
        }

        var step = OwnerSecondFactor.MatchPending(enrolment.Base32Secret, request.TotpCode, now);
        if (step is null)
        {
            pending.CountFailure(PendingTotpEnrolmentKeys.Setup);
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
