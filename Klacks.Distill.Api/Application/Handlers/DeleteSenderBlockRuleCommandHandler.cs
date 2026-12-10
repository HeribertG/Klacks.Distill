// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Removes a sender block rule; false when there is no such rule.
/// </summary>
/// <param name="rules">Stores the rules</param>
public sealed class DeleteSenderBlockRuleCommandHandler(ISenderBlockRuleRepository rules)
    : IRequestHandler<DeleteSenderBlockRuleCommand, bool>
{
    public Task<bool> Handle(DeleteSenderBlockRuleCommand request, CancellationToken cancellationToken) =>
        rules.DeleteAsync(request.Id, cancellationToken);
}
