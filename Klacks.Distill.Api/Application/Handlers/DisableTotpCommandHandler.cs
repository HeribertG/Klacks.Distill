// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Removes the authenticator and every recovery code after a current code from the app, checked by <see cref="StepUpCodeCheck"/> under
/// the step-up brake of this session. Only in the local mode: in the internet mode a connected app is replaced, never removed, because it
/// may be the owner's only second way in besides the password (the setup sets up the app or a passkey; without either the start is
/// refused). Every other session is revoked (login design §4.5); this one stays.
/// </summary>
/// <param name="repository">Reads the owner row</param>
/// <param name="check">Checks the code under the step-up brake</param>
/// <param name="factors">Removes the authenticator</param>
/// <param name="time">The moment of the removal</param>
/// <param name="deployment">The deployment mode</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="gate">Announces the change instead when the session is restricted to the recovery way</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class DisableTotpCommandHandler(
    IOwnerAccountRepository repository,
    StepUpCodeCheck check,
    IOwnerSecondFactorRepository factors,
    TimeProvider time,
    IOptions<DeploymentOptions> deployment,
    SignInEventRecorder events,
    RecoveryRestrictionGate gate,
    ILogger<DisableTotpCommandHandler> logger) : IRequestHandler<DisableTotpCommand, SecondFactorOutcome>
{
    public async Task<SecondFactorOutcome> Handle(DisableTotpCommand request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        if (owner is null)
        {
            return new SecondFactorOutcome(SecondFactorResult.SetupRequired);
        }

        if (!owner.HasTotp || deployment.Value.IsInternet)
        {
            return new SecondFactorOutcome(SecondFactorResult.NotPossible);
        }

        var now = time.GetUtcNow().UtcDateTime;
        var attempt = new StepUpCodeAttempt(request.SessionId, request.Device, SignInEventKind.TotpDisabled, request.Code);
        if (await check.CheckAsync(owner, attempt, now, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        var change = new RestrictedChangeRequest(
            request.RecoveryRestricted, SignInEventKind.TotpDisabled, Guid.Empty, request.SessionId, request.Device, OwnerAuthMethod.PasswordTotp);
        if (await gate.PassOrAnnounceAsync(change, cancellationToken) is { } effectiveUtc)
        {
            return new SecondFactorOutcome(SecondFactorResult.Announced, EffectiveUtc: effectiveUtc);
        }

        if (!await factors.DisableTotpAsync(now, request.SessionId, cancellationToken))
        {
            return new SecondFactorOutcome(SecondFactorResult.NotPossible);
        }

        logger.LogInformation("Authenticator removed, other sessions ended");
        await events.RecordAsync(SignInEventKind.TotpDisabled, SignInEventOutcome.Succeeded, OwnerAuthMethod.PasswordTotp, request.Device, request.SessionId);
        return new SecondFactorOutcome(SecondFactorResult.Done);
    }
}