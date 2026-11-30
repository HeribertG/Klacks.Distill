// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The provider web search with a canned answer, set by the test; it records every call and never reaches a provider.
/// </summary>
internal sealed class FakeProviderWebSearchClient : IProviderWebSearchClient
{
    internal WebSearchAnswer Answer { get; set; } = new(WebSearchCallOutcome.NotSent);

    internal Exception? Throws { get; set; }

    internal List<(string ProviderId, string ApiModelId)> Calls { get; } = [];

    public Task<WebSearchAnswer> SearchAsync(LlmProviderSetting provider, string apiModelId, CancellationToken cancellationToken)
    {
        Calls.Add((provider.ProviderId, apiModelId));
        return Throws is null ? Task.FromResult(Answer) : Task.FromException<WebSearchAnswer>(Throws);
    }
}
