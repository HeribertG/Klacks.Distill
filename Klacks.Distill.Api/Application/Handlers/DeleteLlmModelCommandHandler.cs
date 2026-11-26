// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Deletes a model; the default model is refused, so distilling never loses its model silently.
/// </summary>
/// <param name="repository">Reads the model and removes it when it is not the default</param>
public sealed class DeleteLlmModelCommandHandler(ILlmSettingsRepository repository)
    : IRequestHandler<DeleteLlmModelCommand, DeleteLlmModelResult>
{
    public async Task<DeleteLlmModelResult> Handle(DeleteLlmModelCommand request, CancellationToken cancellationToken)
    {
        var model = await repository.FindModelAsync(request.ModelId, cancellationToken);
        if (model is null)
        {
            return DeleteLlmModelResult.UnknownModel;
        }

        if (model.IsDefault)
        {
            return DeleteLlmModelResult.IsDefault;
        }

        if (await repository.RemoveNonDefaultModelAsync(request.ModelId, cancellationToken))
        {
            return DeleteLlmModelResult.Deleted;
        }

        var current = await repository.FindModelAsync(request.ModelId, cancellationToken);
        return current is null ? DeleteLlmModelResult.UnknownModel : DeleteLlmModelResult.IsDefault;
    }
}
