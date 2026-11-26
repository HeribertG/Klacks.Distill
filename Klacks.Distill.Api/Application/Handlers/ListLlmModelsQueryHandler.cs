// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists the stored models with their default flag.
/// </summary>
/// <param name="repository">Reads the models</param>
public sealed class ListLlmModelsQueryHandler(ILlmSettingsRepository repository)
    : IRequestHandler<ListLlmModelsQuery, List<LlmModelSummary>>
{
    public async Task<List<LlmModelSummary>> Handle(ListLlmModelsQuery request, CancellationToken cancellationToken)
    {
        var models = await repository.ListModelsAsync(cancellationToken);
        return models
            .Select(model => new LlmModelSummary(
                model.ModelId, model.ModelName, model.ApiModelId, model.ProviderId, model.IsEnabled, model.IsDefault))
            .ToList();
    }
}
