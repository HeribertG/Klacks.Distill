// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Checks the one-time setup code of the first setup in the internet mode without starting anything: only while no owner exists, checked
/// and counted by the setup code gate like the steps of the setup (a wrong code counts towards the block and is written to the sign-in
/// log). The setup itself checks the code again. The local mode has no setup code.
/// </summary>
/// <param name="repository">Reads whether an owner exists</param>
/// <param name="setupCode">Checks the setup code</param>
/// <param name="events">Writes the sign-in log</param>
public sealed class CheckSetupCodeCommandHandler(
    IOwnerAccountRepository repository,
    ISetupCodeGate setupCode,
    SignInEventRecorder events) : IRequestHandler<CheckSetupCodeCommand, SecondFactorOutcome>
{
    public async Task<SecondFactorOutcome> Handle(CheckSetupCodeCommand request, CancellationToken cancellationToken)
    {
        if (!setupCode.IsRequired)
        {
            return new SecondFactorOutcome(SecondFactorResult.NotPossible);
        }

        if (await repository.FindAsync(cancellationToken) is not null)
        {
            return new SecondFactorOutcome(SecondFactorResult.AlreadyExists);
        }

        var verdict = setupCode.Verify(request.SetupCode);
        if (verdict.Result == SetupCodeCheck.Blocked)
        {
            return new SecondFactorOutcome(SecondFactorResult.SetupCodeBlocked, verdict.RetryAfter);
        }

        if (verdict.Result != SetupCodeCheck.Accepted)
        {
            await events.RecordAsync(SignInEventKind.Setup, SignInEventOutcome.Failed, null, request.Device, null);
            return new SecondFactorOutcome(SecondFactorResult.SetupCodeRefused);
        }

        return new SecondFactorOutcome(SecondFactorResult.Done);
    }
}
