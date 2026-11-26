// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Decides whether a stored provider can be called: enabled, with an endpoint <see cref="LlmProviderEndpointRule"/> allows,
/// and with a key when it needs one. A model is usable when it is enabled and its provider is.
/// </summary>
internal static class LlmProviderReadiness
{
    internal static bool IsUsable(LlmModelSetting model, LlmProviderSetting provider) =>
        model.IsEnabled && IsUsable(provider);

    internal static bool IsUsable(LlmProviderSetting provider)
    {
        var hasApiKey = !string.IsNullOrEmpty(provider.ProtectedApiKey);
        return provider.IsEnabled
            && LlmProviderEndpointRule.IsAllowed(provider.BaseUrl, provider.RequiresApiKey, hasApiKey)
            && (!provider.RequiresApiKey || hasApiKey);
    }
}
