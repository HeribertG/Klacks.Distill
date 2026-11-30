// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface IProviderWebSearchClient
{
    /// <summary>
    /// Sends the fixed web search prompt to the stored provider with the given model, through the provider's own search tool. Never
    /// throws for a failed call (it comes back as an outcome); only a cancellation by the caller leaves as an exception.
    /// </summary>
    /// <param name="provider">The stored provider that searches</param>
    /// <param name="apiModelId">The model of that provider that searches</param>
    Task<WebSearchAnswer> SearchAsync(LlmProviderSetting provider, string apiModelId, CancellationToken cancellationToken);
}
