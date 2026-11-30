// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The optional body of the provider discovery.
/// </summary>
/// <param name="WebSearch">True also runs one web search with the default model; false or no body is the catalog only</param>
public sealed class DiscoverLlmProvidersInput
{
    public bool WebSearch { get; set; }
}
