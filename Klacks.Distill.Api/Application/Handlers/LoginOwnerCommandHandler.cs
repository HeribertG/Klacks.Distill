// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Checks the owner password under the login throttle. A locked attempt is refused before the password is looked at; a correct
/// password in an old hash format is re-hashed and saved, but only over the hash it was checked against. When a password change won
/// that race, the sign-in still succeeds with the stamp read together with the checked hash; the stamp check on the next request
/// ends that session, so the security stamp stays the single arbiter.
/// </summary>
/// <param name="repository">Reads the owner row, saves a re-hash</param>
/// <param name="hasher">Checks the password</param>
/// <param name="throttle">Brute-force brake shared with the password change</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class LoginOwnerCommandHandler(
    IOwnerAccountRepository repository,
    IOwnerPasswordHasher hasher,
    ILoginThrottle throttle,
    ILogger<LoginOwnerCommandHandler> logger) : IRequestHandler<LoginOwnerCommand, OwnerLoginOutcome>
{
    public async Task<OwnerLoginOutcome> Handle(LoginOwnerCommand request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        if (owner is null)
        {
            return new OwnerLoginOutcome(OwnerLoginResult.SetupRequired, null, null);
        }

        if (throttle.TryReserve() is { } retryAfter)
        {
            logger.LogWarning("Owner sign-in refused: locked after too many wrong passwords");
            return new OwnerLoginOutcome(OwnerLoginResult.Locked, null, retryAfter);
        }

        var check = hasher.Verify(owner.PasswordHash, request.Password);
        if (check == OwnerPasswordCheck.Wrong)
        {
            logger.LogWarning("Owner sign-in refused: wrong password");
            return new OwnerLoginOutcome(OwnerLoginResult.WrongPassword, null, null);
        }

        throttle.Succeeded();
        if (check == OwnerPasswordCheck.CorrectRehashNeeded
            && !await repository.SavePasswordHashAsync(owner.PasswordHash, hasher.Hash(request.Password), cancellationToken))
        {
            logger.LogInformation("Owner password re-hash skipped: the password was changed meanwhile");
        }

        logger.LogInformation("Owner signed in");
        return new OwnerLoginOutcome(OwnerLoginResult.SignedIn, owner.SecurityStamp, null);
    }
}
