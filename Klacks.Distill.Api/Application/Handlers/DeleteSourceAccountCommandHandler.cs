// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Removes an account with its message references and notes from the own storage of Distill, and drops its access token from memory.
/// Nothing happens on the mail server.
/// </summary>
/// <param name="repository">Removes the account</param>
/// <param name="tokenCache">Drops a cached Microsoft access token of the account</param>
public sealed class DeleteSourceAccountCommandHandler(ISourceAccountRepository repository, IMicrosoftAccessTokenCache tokenCache)
    : IRequestHandler<DeleteSourceAccountCommand, bool>
{
    public async Task<bool> Handle(DeleteSourceAccountCommand request, CancellationToken cancellationToken)
    {
        var removed = await repository.RemoveAsync(request.AccountId, cancellationToken);
        tokenCache.Forget(request.AccountId);
        return removed;
    }
}
