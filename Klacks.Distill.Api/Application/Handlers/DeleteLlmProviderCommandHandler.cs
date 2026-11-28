// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Deletes a provider together with its models; the provider of the default model is refused, so distilling never loses its model
/// silently. The token usage is not touched (it is counted per day, not per provider), so the daily budget count does not drop.
/// A pass that is running keeps the provider it resolved at its start in memory and is not affected.
/// </summary>
/// <param name="repository">Removes provider and models in one transaction</param>
public sealed class DeleteLlmProviderCommandHandler(ILlmSettingsRepository repository)
    : IRequestHandler<DeleteLlmProviderCommand, DeleteLlmProviderResult>
{
    public Task<DeleteLlmProviderResult> Handle(DeleteLlmProviderCommand request, CancellationToken cancellationToken) =>
        repository.RemoveProviderAsync(request.ProviderId, cancellationToken);
}
