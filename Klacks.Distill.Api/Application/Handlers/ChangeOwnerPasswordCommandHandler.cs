// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Replaces the owner password after checking the current one under the login throttle (a wrong current password counts like a
/// wrong sign-in). The new hash is stored and every other session is revoked in one transaction; the session of the request stays
/// signed in with its cookie unchanged.
/// </summary>
/// <param name="repository">Reads the owner row and stores the new hash, ending the other sessions</param>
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
            return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.SetupRequired, null);
        }

        if (throttle.TryReserve() is { } retryAfter)
        {
            logger.LogWarning("Owner password change refused: locked after too many wrong passwords");
            return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.Locked, retryAfter);
        }

        if (hasher.Verify(owner.PasswordHash, request.CurrentPassword) == OwnerPasswordCheck.Wrong)
        {
            logger.LogWarning("Owner password change refused: wrong current password");
            return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.WrongPassword, null);
        }

        throttle.Succeeded();
        if (!await repository.SavePasswordAsync(
                hasher.Hash(request.NewPassword), clock.UtcNow, request.CurrentSessionId, cancellationToken))
        {
            return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.SetupRequired, null);
        }

        logger.LogInformation("Owner password changed, other sessions ended");
        return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.Changed, null);
    }
}
