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
/// Creates the owner on first start, only while none exists. The password is hashed before it reaches the repository.
/// </summary>
/// <param name="repository">Stores the owner row</param>
/// <param name="hasher">Hashes the password</param>
/// <param name="clock">Creation time</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class SetupOwnerCommandHandler(
    IOwnerAccountRepository repository,
    IOwnerPasswordHasher hasher,
    IDistillClock clock,
    ILogger<SetupOwnerCommandHandler> logger) : IRequestHandler<SetupOwnerCommand, SetupOwnerOutcome>
{
    public async Task<SetupOwnerOutcome> Handle(SetupOwnerCommand request, CancellationToken cancellationToken)
    {
        if (await repository.FindAsync(cancellationToken) is not null)
        {
            logger.LogWarning("Owner setup refused: an owner exists already");
            return new SetupOwnerOutcome(SetupOwnerResult.AlreadyExists, null);
        }

        var now = clock.UtcNow;
        var owner = new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount,
            PasswordHash = hasher.Hash(request.Password),
            SecurityStamp = SecurityStamps.New(),
            CreatedUtc = now,
            PasswordChangedUtc = now,
        };

        if (!await repository.TryAddAsync(owner, cancellationToken))
        {
            logger.LogWarning("Owner setup refused: another setup finished first");
            return new SetupOwnerOutcome(SetupOwnerResult.AlreadyExists, null);
        }

        logger.LogInformation("Owner account created");
        return new SetupOwnerOutcome(SetupOwnerResult.Created, owner.SecurityStamp);
    }
}
