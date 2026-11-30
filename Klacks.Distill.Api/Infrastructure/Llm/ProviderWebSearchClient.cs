// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Llm;

/// <summary>
/// Sends the fixed web search prompt to a stored provider's own search tool (<see cref="ProviderWebSearchRequest"/>), through the
/// provider's own client setup (<see cref="LlmProviderFactory.CreateProvider"/>: its key headers and its stored endpoint) on a client
/// that follows no redirect, reads at most <see cref="MaxAnswerBytes"/> and gives up after <see cref="WebSearchLimits.TimeoutSeconds"/>.
/// Like the model update it calls only the endpoint the owner stored. The outcome says what happened to the call: a provider without an
/// adapter, an undecryptable key, a stored setup that cannot be applied (a key that is no header value, an endpoint that is no address) or a
/// failure before the first byte left (connection, name resolution, TLS or proxy tunnel) was never sent; a non-2xx answer is refused (only its status is logged, never its
/// text); any other transport failure, a timeout, a body over the cap or an answer that cannot be read may have been sent and is unconfirmed; only a caller's cancellation
/// leaves as an exception.
/// </summary>
/// <param name="httpClientFactory">Supplies the web search client</param>
/// <param name="providers">Builds the client of a stored provider with its decrypted key</param>
/// <param name="logger">Receives the status or the kind of a failure</param>
public sealed class ProviderWebSearchClient(IHttpClientFactory httpClientFactory, LlmProviderFactory providers, ILogger<ProviderWebSearchClient> logger)
    : IProviderWebSearchClient
{
    public const string HttpClientName = "llm-web-search";
    public const int MaxAnswerBytes = 4 * 1024 * 1024;

    internal TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(WebSearchLimits.TimeoutSeconds);

    public async Task<WebSearchAnswer> SearchAsync(LlmProviderSetting provider, string apiModelId, CancellationToken cancellationToken)
    {
        if (WebSearchProviders.AdapterOf(provider.ProviderId) is not { } adapter)
        {
            return new WebSearchAnswer(WebSearchCallOutcome.NotSent);
        }

        using var client = httpClientFactory.CreateClient(HttpClientName);
        if (!TryConfigure(provider, client))
        {
            return new WebSearchAnswer(WebSearchCallOutcome.NotSent);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            using var request = ProviderWebSearchRequest.Create(adapter, apiModelId, client.BaseAddress);
            using var response = await SendAsync(client, request, provider.ProviderId, timeout.Token);
            if (response is null)
            {
                return new WebSearchAnswer(WebSearchCallOutcome.NotSent);
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("The web search of provider {ProviderId} answered {StatusCode}", provider.ProviderId, (int)response.StatusCode);
                return new WebSearchAnswer(WebSearchCallOutcome.Refused);
            }

            var body = await CappedBody.ReadAsync(response, MaxAnswerBytes, timeout.Token);
            return (body is null ? null : ProviderWebSearchReply.Read(adapter, body)) ?? new WebSearchAnswer(WebSearchCallOutcome.Unconfirmed);
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning("The web search of provider {ProviderId} got no usable answer ({ExceptionType})", provider.ProviderId, exception.GetType().Name);
            return new WebSearchAnswer(WebSearchCallOutcome.Unconfirmed);
        }
    }

    private static bool FailedBeforeSending(HttpRequestError error) =>
        error is HttpRequestError.ConnectionError
            or HttpRequestError.NameResolutionError
            or HttpRequestError.SecureConnectionError
            or HttpRequestError.ProxyTunnelError;

    private bool TryConfigure(LlmProviderSetting provider, HttpClient client)
    {
        try
        {
            return providers.CreateProvider(provider, client) is not null && client.BaseAddress is not null;
        }
        catch (Exception exception)
        {
            logger.LogWarning("The web search of provider {ProviderId} could not be set up ({ExceptionType})", provider.ProviderId, exception.GetType().Name);
            return false;
        }
    }

    private async Task<HttpResponseMessage?> SendAsync(HttpClient client, HttpRequestMessage request, string providerId, CancellationToken cancellationToken)
    {
        try
        {
            return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException exception) when (FailedBeforeSending(exception.HttpRequestError))
        {
            logger.LogWarning("The web search of provider {ProviderId} found no connection ({ExceptionType})", providerId, exception.GetType().Name);
            return null;
        }
    }
}
