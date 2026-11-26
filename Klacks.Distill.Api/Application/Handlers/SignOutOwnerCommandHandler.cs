// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Signs the owner out everywhere: a new security stamp makes every cookie issued with the old one worthless, so a copied cookie
/// cannot outlive the sign-out. There is one owner, so ending all sessions is intended. Nothing is logged but the fact.
/// </summary>
/// <param name="repository">Stores the new security stamp</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class SignOutOwnerCommandHandler(IOwnerAccountRepository repository, ILogger<SignOutOwnerCommandHandler> logger)
    : IRequestHandler<SignOutOwnerCommand, Unit>
{
    public async Task<Unit> Handle(SignOutOwnerCommand request, CancellationToken cancellationToken)
    {
        if (await repository.SaveSecurityStampAsync(SecurityStamps.New(), cancellationToken))
        {
            logger.LogInformation("Owner signed out, all sessions ended");
        }

        return Unit.Value;
    }
}
