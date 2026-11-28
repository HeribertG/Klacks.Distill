// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One provider of the built-in catalog.
/// </summary>
/// <param name="ProviderId">Id the provider would be created with</param>
/// <param name="ProviderName">Display name</param>
/// <param name="BaseUrl">Verified endpoint, with a trailing slash</param>
/// <param name="RequiresApiKey">Whether the provider needs a key</param>
/// <param name="DocsUrl">Documentation of the provider's API</param>
/// <param name="ApiVersion">API version the provider client needs, or null</param>
public sealed record KnownLlmProviderEntry(
    string ProviderId,
    string ProviderName,
    string BaseUrl,
    bool RequiresApiKey,
    string DocsUrl,
    string? ApiVersion = null);
