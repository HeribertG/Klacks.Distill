// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Removes the authenticator and every recovery code after a current code from the app, checked under the step-up brake of this session.
/// Only in the local mode: the internet mode never runs without an authenticator (it would refuse the next start and every sign-in), so
/// there the owner replaces it instead. Every other session is revoked (login design §4.5); this one stays.
/// </summary>
/// <param name="repository">Reads the owner row</param>
/// <param name="secondFactor">Checks the code</param>
/// <param name="factors">Stores the accepted step and removes the authenticator</param>
/// <param name="throttle">The persistent brake</param>
/// <param name="time">The moment of the removal</param>
/// <param name="deployment">The deployment mode</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class DisableTotpCommandHandler(
    IOwnerAccountRepository repository,
    OwnerSecondFactor secondFactor,
    IOwnerSecondFactorRepository factors,
    IAuthThrottleRepository throttle,
    TimeProvider time,
    IOptions<DeploymentOptions> deployment,
    SignInEventRecorder events,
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

        var counters = AuthThrottleCounters.ForStepUp(request.SessionId);
        var now = time.GetUtcNow().UtcDateTime;
        var reservation = await throttle.ReserveAsync(counters, now, cancellationToken);
        if (reservation.RetryAfter is { } retryAfter)
        {
            return new SecondFactorOutcome(SecondFactorResult.Locked, retryAfter);
        }

        var step = secondFactor.MatchTotp(owner, request.Code, now);
        if (step is null || !await factors.TryAcceptTotpStepAsync(step.Value, cancellationToken))
        {
            logger.LogWarning("Authenticator removal refused: wrong code");
            await events.RecordFailureAsync(SignInEventKind.TotpDisabled, OwnerAuthMethod.PasswordTotp, request.Device, request.SessionId, reservation);
            return new SecondFactorOutcome(SecondFactorResult.Refused);
        }

        await throttle.ClearAsync(counters, cancellationToken);
        if (!await factors.DisableTotpAsync(now, request.SessionId, cancellationToken))
        {
            return new SecondFactorOutcome(SecondFactorResult.NotPossible);
        }

        logger.LogInformation("Authenticator removed, other sessions ended");
        await events.RecordAsync(SignInEventKind.TotpDisabled, SignInEventOutcome.Succeeded, OwnerAuthMethod.PasswordTotp, request.Device, request.SessionId);
        return new SecondFactorOutcome(SecondFactorResult.Done);
    }
}
