// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes key, endpoint and enabled flag of one stored provider. The key is encrypted before it is stored.
/// Returns <see cref="UpdateLlmProviderResult.UnknownProvider"/> for an unknown provider id and
/// <see cref="UpdateLlmProviderResult.InvalidBaseUrl"/>, changing nothing, when the resulting endpoint breaks <see cref="LlmProviderEndpointRule"/>.
/// </summary>
/// <param name="repository">Reads and saves the provider</param>
/// <param name="protector">Encrypts the API key</param>
public sealed class UpdateLlmProviderCommandHandler(
    ILlmSettingsRepository repository,
    ISecretProtector protector) : IRequestHandler<UpdateLlmProviderCommand, UpdateLlmProviderResult>
{
    public async Task<UpdateLlmProviderResult> Handle(UpdateLlmProviderCommand request, CancellationToken cancellationToken)
    {
        var provider = await repository.FindProviderAsync(request.ProviderId, cancellationToken);
        if (provider is null)
        {
            return UpdateLlmProviderResult.UnknownProvider;
        }

        var input = request.Input;
        var resultingBaseUrl = string.IsNullOrWhiteSpace(input.BaseUrl) ? provider.BaseUrl : input.BaseUrl.Trim();
        var resultingHasApiKey = !input.ClearApiKey
            && (!string.IsNullOrWhiteSpace(input.ApiKey) || !string.IsNullOrEmpty(provider.ProtectedApiKey));
        if (!LlmProviderEndpointRule.IsAllowed(resultingBaseUrl, provider.RequiresApiKey, resultingHasApiKey))
        {
            return UpdateLlmProviderResult.InvalidBaseUrl;
        }

        if (input.ClearApiKey)
        {
            provider.ProtectedApiKey = null;
        }
        else if (!string.IsNullOrWhiteSpace(input.ApiKey))
        {
            provider.ProtectedApiKey = protector.Protect(input.ApiKey.Trim());
        }

        if (!string.IsNullOrWhiteSpace(input.BaseUrl))
        {
            provider.BaseUrl = input.BaseUrl.Trim();
        }

        provider.IsEnabled = input.IsEnabled;
        await repository.SaveChangesAsync(cancellationToken);
        return UpdateLlmProviderResult.Updated;
    }
}
