// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes key, endpoint, enabled flag, and (when sent) name, key requirement, API version and priority of one stored provider; a
/// field left out (null) keeps its stored value. The name is cleaned like an untrusted name; one that is empty after cleaning is
/// <see cref="UpdateLlmProviderResult.InvalidProviderName"/> and nothing changes. The key is encrypted before it is stored. Whenever the
/// resulting provider needs no key (<c>RequiresApiKey</c> sent as false, or stored false and not sent), the stored key is deleted and no
/// key the request carries is stored (no secret is kept that is never needed).
/// A sent endpoint goes through <see cref="ProviderBaseUrlRule"/>, the rule of the create route too.
/// A new endpoint on another scheme, host or port clears the stored key unless a key comes with the same request, so a key never
/// travels to a host it was not entered for.
/// Returns <see cref="UpdateLlmProviderResult.UnknownProvider"/> for an unknown provider id and
/// <see cref="UpdateLlmProviderResult.InvalidBaseUrl"/>, changing nothing, when the resulting endpoint breaks <see cref="LlmProviderEndpointRule"/>.
/// A key that is stored by this request switches the provider on, whatever the enabled flag says, also when the owner had switched it
/// off by hand (owner decision 2026-12-07: "who enters a key, switches it on"); a save without a new key sets the enabled flag as sent.
/// A new endpoint on another scheme, host or port writes <see cref="SignInEventKind.LlmProviderEndpointChanged"/> to the sign-in log (a
/// security alert: the messages go there from now on).
/// </summary>
/// <param name="repository">Reads and saves the provider</param>
/// <param name="protector">Encrypts the API key</param>
/// <param name="events">Writes the sign-in log row of a new endpoint</param>
public sealed class UpdateLlmProviderCommandHandler(
    ILlmSettingsRepository repository,
    ISecretProtector protector,
    SignInEventRecorder events) : IRequestHandler<UpdateLlmProviderCommand, UpdateLlmProviderResult>
{
    public async Task<UpdateLlmProviderResult> Handle(UpdateLlmProviderCommand request, CancellationToken cancellationToken)
    {
        var provider = await repository.FindProviderAsync(request.ProviderId, cancellationToken);
        if (provider is null)
        {
            return UpdateLlmProviderResult.UnknownProvider;
        }

        var input = request.Input;
        var name = input.ProviderName is null ? provider.ProviderName : TextSanitizer.CleanName(input.ProviderName, LlmProviderRules.NameMaxLength);
        if (name.Length == 0)
        {
            return UpdateLlmProviderResult.InvalidProviderName;
        }

        var baseUrlSent = !string.IsNullOrWhiteSpace(input.BaseUrl);
        var resultingRequiresApiKey = input.RequiresApiKey ?? provider.RequiresApiKey;
        var keyDropped = input.ClearApiKey || !resultingRequiresApiKey;
        var endpointChanged = baseUrlSent && !LlmProviderEndpointRule.IsSameEndpoint(provider.BaseUrl, input.BaseUrl!.Trim());
        var newKeySent = !keyDropped && !string.IsNullOrWhiteSpace(input.ApiKey);
        var storedKeyStays = !keyDropped && !endpointChanged && !string.IsNullOrEmpty(provider.ProtectedApiKey);
        var resultingHasApiKey = newKeySent || storedKeyStays;
        var resultingBaseUrl = baseUrlSent
            ? ProviderBaseUrlRule.Normalize(input.BaseUrl, resultingRequiresApiKey, resultingHasApiKey)
            : provider.BaseUrl;
        if (resultingBaseUrl is null
            || !LlmProviderEndpointRule.IsAllowed(resultingBaseUrl, resultingRequiresApiKey, resultingHasApiKey))
        {
            return UpdateLlmProviderResult.InvalidBaseUrl;
        }

        provider.ProviderName = name;
        provider.RequiresApiKey = resultingRequiresApiKey;
        provider.ApiVersion = input.ApiVersion switch
        {
            null => provider.ApiVersion,
            { Length: 0 } => null,
            _ => input.ApiVersion,
        };
        provider.Priority = input.Priority ?? provider.Priority;

        if (newKeySent)
        {
            provider.ProtectedApiKey = protector.Protect(input.ApiKey!.Trim());
        }
        else if (!storedKeyStays)
        {
            provider.ProtectedApiKey = null;
        }

        if (baseUrlSent)
        {
            provider.BaseUrl = resultingBaseUrl;
        }

        provider.IsEnabled = newKeySent || input.IsEnabled;
        await repository.SaveChangesAsync(cancellationToken);
        if (endpointChanged)
        {
            await events.RecordAsync(SignInEventKind.LlmProviderEndpointChanged, SignInEventOutcome.Succeeded, null, request.Device, request.SessionId);
        }

        return UpdateLlmProviderResult.Updated;
    }
}
