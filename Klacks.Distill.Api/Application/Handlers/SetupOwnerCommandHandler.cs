// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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
/// checked after the owner check and before anything is stored; the code is retired once the owner exists; too many wrong codes block the setup for a while. The password is hashed
/// before it reaches the repository. The new owner is signed in on this device with the first server-side session. A wrong setup code
/// and the finished setup are written to the sign-in log; a blocked code and a setup refused because an owner exists write nothing.
/// </summary>
/// <param name="repository">Stores the owner row</param>
/// <param name="hasher">Hashes the password</param>
/// <param name="clock">Creation time</param>
/// <param name="setupCode">Checks and retires the setup code of the internet mode</param>
/// <param name="sessions">Opens the first session</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class SetupOwnerCommandHandler(
    IOwnerAccountRepository repository,
    IOwnerPasswordHasher hasher,
    IDistillClock clock,
    ISetupCodeGate setupCode,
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

        if (!await repository.TryAddAsync(owner, cancellationToken))
        {
            logger.LogWarning("Owner setup refused: another setup finished first");
            return new SetupOwnerOutcome(SetupOwnerResult.AlreadyExists, null);
        }

        setupCode.Retire();
        logger.LogInformation("Owner account created");
        var opened = await sessions.OpenAsync(owner.PasswordHash, OwnerAuthMethod.Password, request.Device, null, cancellationToken);
        await events.RecordAsync(SignInEventKind.Setup, SignInEventOutcome.Succeeded, OwnerAuthMethod.Password, request.Device, opened?.Id);
        return new SetupOwnerOutcome(SetupOwnerResult.Created, opened?.PlainToken);
    }
}
