// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Removes an account with its message references and notes from the own storage of Distill. Nothing happens on the mail server.
/// </summary>
/// <param name="repository">Removes the account</param>
public sealed class DeleteSourceAccountCommandHandler(ISourceAccountRepository repository)
    : IRequestHandler<DeleteSourceAccountCommand, bool>
{
    public Task<bool> Handle(DeleteSourceAccountCommand request, CancellationToken cancellationToken) =>
        repository.RemoveAsync(request.AccountId, cancellationToken);
}
