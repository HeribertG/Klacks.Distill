// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Replaces the owner password after checking the current one under the login throttle (a wrong current password counts like a
/// wrong sign-in). The new password gets a new security stamp, which ends every other session at once.
/// </summary>
/// <param name="repository">Reads the owner row and stores the new hash and stamp</param>
/// <param name="hasher">Checks the current and hashes the new password</param>
/// <param name="throttle">Brute-force brake shared with the sign-in</param>
/// <param name="clock">Time of the change</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class ChangeOwnerPasswordCommandHandler(
    IOwnerAccountRepository repository,
    IOwnerPasswordHasher hasher,
    ILoginThrottle throttle,
    IDistillClock clock,
    ILogger<ChangeOwnerPasswordCommandHandler> logger) : IRequestHandler<ChangeOwnerPasswordCommand, ChangeOwnerPasswordOutcome>
{
    public async Task<ChangeOwnerPasswordOutcome> Handle(ChangeOwnerPasswordCommand request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        if (owner is null)
        {
            return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.SetupRequired, null, null);
        }

        if (throttle.TryReserve() is { } retryAfter)
        {
            logger.LogWarning("Owner password change refused: locked after too many wrong passwords");
            return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.Locked, null, retryAfter);
        }

        if (hasher.Verify(owner.PasswordHash, request.CurrentPassword) == OwnerPasswordCheck.Wrong)
        {
            logger.LogWarning("Owner password change refused: wrong current password");
            return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.WrongPassword, null, null);
        }

        throttle.Succeeded();
        var stamp = SecurityStamps.New();
        if (!await repository.SavePasswordAsync(hasher.Hash(request.NewPassword), stamp, clock.UtcNow, cancellationToken))
        {
            return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.SetupRequired, null, null);
        }

        logger.LogInformation("Owner password changed");
        return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.Changed, stamp, null);
    }
}
