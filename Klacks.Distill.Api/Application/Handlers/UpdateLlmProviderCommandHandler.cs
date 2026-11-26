// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes key, endpoint and enabled flag of one stored provider. The key is encrypted before it is stored.
/// Returns false for an unknown provider id.
/// </summary>
/// <param name="repository">Reads and saves the provider</param>
/// <param name="protector">Encrypts the API key</param>
public sealed class UpdateLlmProviderCommandHandler(
    ILlmSettingsRepository repository,
    ISecretProtector protector) : IRequestHandler<UpdateLlmProviderCommand, bool>
{
    public async Task<bool> Handle(UpdateLlmProviderCommand request, CancellationToken cancellationToken)
    {
        var provider = await repository.FindProviderAsync(request.ProviderId, cancellationToken);
        if (provider is null)
        {
            return false;
        }

        var input = request.Input;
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
        return true;
    }
}
