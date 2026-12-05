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
/// The step-up of a signed-in session (login design §4.1, §4.3): the password and, when the owner has an authenticator, its code are
/// checked under the brake of this session (<see cref="AuthThrottleCounters.ForStepUp"/>, counted before the check), and on success only
/// the session's <c>authenticated_utc</c> is renewed; the session id and the cookie stay, so other tabs on the same cookie go on working.
/// The internet mode never accepts the password alone. A recovery code is not a step-up. Every attempt is written to the sign-in log.
/// </summary>
/// <param name="repository">Reads the owner row</param>
/// <param name="hasher">Checks the password</param>
/// <param name="secondFactor">Checks the authenticator code</param>
/// <param name="factors">Stores the accepted step</param>
/// <param name="sessions">Renews the freshness of the session</param>
/// <param name="throttle">The persistent brake</param>
/// <param name="time">The moment of the step-up</param>
/// <param name="deployment">The deployment mode</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class StepUpOwnerCommandHandler(
    IOwnerAccountRepository repository,
    IOwnerPasswordHasher hasher,
    OwnerSecondFactor secondFactor,
    IOwnerSecondFactorRepository factors,
    IOwnerSessionRepository sessions,
    IAuthThrottleRepository throttle,
    TimeProvider time,
    IOptions<DeploymentOptions> deployment,
    SignInEventRecorder events,
    ILogger<StepUpOwnerCommandHandler> logger) : IRequestHandler<StepUpOwnerCommand, SecondFactorOutcome>
{
    public async Task<SecondFactorOutcome> Handle(StepUpOwnerCommand request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        if (owner is null)
        {
            return new SecondFactorOutcome(SecondFactorResult.SetupRequired);
        }

        var needsCode = owner.HasTotp || deployment.Value.IsInternet;
        if (needsCode && request.TotpCode is null)
        {
            return new SecondFactorOutcome(SecondFactorResult.CodeMissing);
        }

        var method = needsCode ? OwnerAuthMethod.PasswordTotp : OwnerAuthMethod.Password;
        var counters = AuthThrottleCounters.ForStepUp(request.SessionId);
        var now = time.GetUtcNow().UtcDateTime;
        var reservation = await throttle.ReserveAsync(counters, now, cancellationToken);
        if (reservation.RetryAfter is { } retryAfter)
        {
            logger.LogWarning("Step-up refused: locked after too many failed attempts");
            return new SecondFactorOutcome(SecondFactorResult.Locked, retryAfter);
        }

        var passwordRight = hasher.Verify(owner.PasswordHash, request.Password) != OwnerPasswordCheck.Wrong;
        var step = needsCode ? secondFactor.MatchTotp(owner, request.TotpCode, now) : null;
        var codeRight = !needsCode || (passwordRight && step is not null && await factors.TryAcceptTotpStepAsync(step.Value, cancellationToken));
        if (!passwordRight || !codeRight)
        {
            logger.LogWarning("Step-up refused: wrong password or code");
            await events.RecordFailureAsync(SignInEventKind.StepUp, method, request.Device, request.SessionId, reservation);
            return new SecondFactorOutcome(SecondFactorResult.Refused);
        }

        await throttle.ClearAsync(counters, cancellationToken);
        if (!await sessions.RenewAuthenticationAsync(request.SessionId, now, cancellationToken))
        {
            return new SecondFactorOutcome(SecondFactorResult.SetupRequired);
        }

        logger.LogInformation("Step-up done");
        await events.RecordAsync(SignInEventKind.StepUp, SignInEventOutcome.Succeeded, method, request.Device, request.SessionId);
        return new SecondFactorOutcome(SecondFactorResult.Done);
    }
}
