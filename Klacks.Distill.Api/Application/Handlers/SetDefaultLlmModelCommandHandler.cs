// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Makes a model the default. Only a model that is usable according to <see cref="LlmProviderReadiness"/>
/// (enabled, provider enabled with endpoint and key) can become default; the previous default is cleared in the same transaction.
/// </summary>
/// <param name="repository">Reads model and provider, switches the default</param>
public sealed class SetDefaultLlmModelCommandHandler(ILlmSettingsRepository repository)
    : IRequestHandler<SetDefaultLlmModelCommand, SetDefaultLlmModelResult>
{
    public async Task<SetDefaultLlmModelResult> Handle(SetDefaultLlmModelCommand request, CancellationToken cancellationToken)
    {
        var model = await repository.FindModelAsync(request.ModelId, cancellationToken);
        if (model is null)
        {
            return SetDefaultLlmModelResult.UnknownModel;
        }

        var provider = await repository.FindProviderAsync(model.ProviderId, cancellationToken);
        if (provider is null || !LlmProviderReadiness.IsUsable(model, provider))
        {
            return SetDefaultLlmModelResult.ProviderNotReady;
        }

        var switched = await repository.SetDefaultModelAsync(model.ModelId, cancellationToken);
        return switched ? SetDefaultLlmModelResult.Done : SetDefaultLlmModelResult.UnknownModel;
    }
}
