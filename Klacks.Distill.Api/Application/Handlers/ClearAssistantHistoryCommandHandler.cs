// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Deletes every message of the assistant history.
/// </summary>
/// <param name="repository">Deletes the stored messages</param>
public sealed class ClearAssistantHistoryCommandHandler(IAssistantHistoryRepository repository) : IRequestHandler<ClearAssistantHistoryCommand>
{
    public async Task<Unit> Handle(ClearAssistantHistoryCommand request, CancellationToken cancellationToken)
    {
        await repository.DeleteAllAsync(cancellationToken);
        return Unit.Value;
    }
}
