// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Replaces every recovery code with a new set, while an authenticator is set up (the codes stand in for its code); every earlier code,
/// used or not, stops working at once. The route requires a fresh sign-in and, by <see cref="CurrentCodeRule"/>, a current code of the
/// authenticator (checked by <see cref="StepUpCodeCheck"/>). The new codes are in the answer, the only time they are shown.
/// </summary>
/// <param name="repository">Reads the owner row</param>
/// <param name="check">Checks the current code under the step-up brake</param>
/// <param name="secondFactor">Makes the codes</param>
/// <param name="factors">Stores them</param>
/// <param name="time">The creation time</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class RenewRecoveryCodesCommandHandler(
    IOwnerAccountRepository repository,
    StepUpCodeCheck check,
    OwnerSecondFactor secondFactor,
    IOwnerSecondFactorRepository factors,
    TimeProvider time,
    SignInEventRecorder events,
    ILogger<RenewRecoveryCodesCommandHandler> logger) : IRequestHandler<RenewRecoveryCodesCommand, SecondFactorOutcome>
{
    public async Task<SecondFactorOutcome> Handle(RenewRecoveryCodesCommand request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        if (owner is null)
        {
            return new SecondFactorOutcome(SecondFactorResult.SetupRequired);
        }

        if (!owner.HasTotp)
        {
            return new SecondFactorOutcome(SecondFactorResult.NotPossible);
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (CurrentCodeRule.Applies(owner, request.SessionAuthMethod))
        {
            if (request.CurrentCode is null)
            {
                return new SecondFactorOutcome(SecondFactorResult.CodeMissing);
            }

            var attempt = new StepUpCodeAttempt(request.SessionId, request.Device, SignInEventKind.RecoveryCodesRenewed, request.CurrentCode);
            if (await check.CheckAsync(owner, attempt, now, cancellationToken) is { } refusal)
            {
                return refusal;
            }
        }

        var codes = secondFactor.NewRecoveryCodes(now);
        if (!await factors.ReplaceRecoveryCodesAsync(codes.Rows, cancellationToken))
        {
            return new SecondFactorOutcome(SecondFactorResult.NotPossible);
        }

        logger.LogInformation("Recovery codes renewed");
        await events.RecordAsync(SignInEventKind.RecoveryCodesRenewed, SignInEventOutcome.Succeeded, null, request.Device, request.SessionId);
        return new SecondFactorOutcome(SecondFactorResult.Done, RecoveryCodes: codes.Plain);
    }
}