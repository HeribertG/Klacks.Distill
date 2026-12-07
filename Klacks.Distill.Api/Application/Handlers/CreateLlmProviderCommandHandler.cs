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
/// must pass <see cref="ProviderBaseUrlRule"/> and is stored normalised; the key is encrypted before it is stored, and a provider that
/// needs no key stores none (a key sent with it is dropped). A provider stored with a key is switched on, whatever the enabled flag says
/// (owner decision 2026-12-07: "who enters a key, switches it on"). Nothing is stored
/// for a name that is empty after cleaning, a refused endpoint, or an id that exists in any letter case. A provider stored with an
/// endpoint of its own writes <see cref="SignInEventKind.LlmProviderEndpointChanged"/> to the sign-in log (a security alert: the
/// messages go there from now on).
/// </summary>
/// <param name="repository">Stores the provider</param>
/// <param name="protector">Encrypts the API key</param>
/// <param name="events">Writes the sign-in log row of a new endpoint</param>
public sealed class CreateLlmProviderCommandHandler(
    ILlmSettingsRepository repository,
    ISecretProtector protector,
    SignInEventRecorder events) : IRequestHandler<CreateLlmProviderCommand, CreateLlmProviderResult>
{
    public async Task<CreateLlmProviderResult> Handle(CreateLlmProviderCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        var name = TextSanitizer.CleanName(input.ProviderName, LlmProviderRules.NameMaxLength);
        if (name.Length == 0)
        {
            return CreateLlmProviderResult.InvalidProviderName;
        }

        var apiKey = input.RequiresApiKey && !string.IsNullOrWhiteSpace(input.ApiKey) ? input.ApiKey.Trim() : null;
        string? baseUrl = null;
        if (input.BaseUrl is not null)
        {
            baseUrl = ProviderBaseUrlRule.Normalize(input.BaseUrl, input.RequiresApiKey, apiKey is not null);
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
            ProtectedApiKey = apiKey is null ? null : protector.Protect(apiKey),
            BaseUrl = baseUrl,
            ApiVersion = string.IsNullOrEmpty(input.ApiVersion) ? null : input.ApiVersion,
            RequiresApiKey = input.RequiresApiKey,
            IsEnabled = apiKey is not null || input.IsEnabled,
            Priority = input.Priority,
        };

        if (!await repository.TryAddProviderAsync(provider, cancellationToken))
        {
            return CreateLlmProviderResult.DuplicateProviderId;
        }

        if (baseUrl is not null)
        {
            await events.RecordAsync(SignInEventKind.LlmProviderEndpointChanged, SignInEventOutcome.Succeeded, null, request.Device, request.SessionId);
        }

        return CreateLlmProviderResult.Created;
    }
}
