// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Decides whether a stored provider can be called: enabled, with an endpoint, and with a key when it needs one.
/// A model is usable when it is enabled and its provider is.
/// </summary>
internal static class LlmProviderReadiness
{
    internal static bool IsUsable(LlmModelSetting model, LlmProviderSetting provider) =>
        model.IsEnabled && IsUsable(provider);

    internal static bool IsUsable(LlmProviderSetting provider) =>
        provider.IsEnabled
        && !string.IsNullOrWhiteSpace(provider.BaseUrl)
        && (!provider.RequiresApiKey || !string.IsNullOrEmpty(provider.ProtectedApiKey));
}
