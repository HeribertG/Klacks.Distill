// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Adds a provider the owner names. The name is cleaned like an untrusted name (<see cref="TextSanitizer.CleanName"/>); the endpoint
/// must pass <see cref="NewProviderBaseUrlRule"/> and is stored normalised; the key is encrypted before it is stored. Nothing is stored
/// for a name that is empty after cleaning, a refused endpoint, or an id that exists in any letter case.
/// </summary>
/// <param name="repository">Stores the provider</param>
/// <param name="protector">Encrypts the API key</param>
public sealed class CreateLlmProviderCommandHandler(
    ILlmSettingsRepository repository,
    ISecretProtector protector) : IRequestHandler<CreateLlmProviderCommand, CreateLlmProviderResult>
{
    public async Task<CreateLlmProviderResult> Handle(CreateLlmProviderCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        var name = TextSanitizer.CleanName(input.ProviderName, LlmProviderRules.NameMaxLength);
        if (name.Length == 0)
        {
            return CreateLlmProviderResult.InvalidProviderName;
        }

        string? baseUrl = null;
        if (input.BaseUrl is not null)
        {
            baseUrl = NewProviderBaseUrlRule.Normalize(input.BaseUrl);
            if (baseUrl is null)
            {
                return CreateLlmProviderResult.InvalidBaseUrl;
            }
        }

        var provider = new LlmProviderSetting
        {
            Id = Guid.NewGuid(),
            ProviderId = input.ProviderId,
            ProviderName = name,
            ProtectedApiKey = string.IsNullOrWhiteSpace(input.ApiKey) ? null : protector.Protect(input.ApiKey.Trim()),
            BaseUrl = baseUrl,
            ApiVersion = string.IsNullOrEmpty(input.ApiVersion) ? null : input.ApiVersion,
            RequiresApiKey = input.RequiresApiKey,
            IsEnabled = input.IsEnabled,
            Priority = input.Priority,
        };

        return await repository.TryAddProviderAsync(provider, cancellationToken)
            ? CreateLlmProviderResult.Created
            : CreateLlmProviderResult.DuplicateProviderId;
    }
}
