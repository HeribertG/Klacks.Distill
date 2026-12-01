// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Passes every call on to the provider behind it and keeps the request objects as they were handed over, so a test can send exactly
/// those requests through another path of the provider later.
/// </summary>
/// <param name="inner">The provider behind the tap</param>
internal sealed class RequestTapProvider(ILLMProvider inner) : ILLMProvider
{
    internal List<LLMProviderRequest> Requests { get; } = [];

    public string ProviderId => inner.ProviderId;

    public string ProviderName => inner.ProviderName;

    public bool IsEnabled => inner.IsEnabled;

    public bool SupportsStreaming => inner.SupportsStreaming;

    public void Configure(Klacks.Distill.Api.Domain.Models.Assistant.LLMProvider providerConfig) => inner.Configure(providerConfig);

    public Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        return inner.ProcessAsync(request, cancellationToken);
    }

    public Task<bool> ValidateApiKeyAsync(string apiKey) => inner.ValidateApiKeyAsync(apiKey);

    public IAsyncEnumerable<string> ProcessStreamAsync(LLMProviderRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        return inner.ProcessStreamAsync(request, cancellationToken);
    }
}
