// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Llm;

/// <summary>
/// Probes a catalog endpoint with one GET of "models" below it, without any key, through the discovery client (no redirects, private
/// networks blocked, small answer cap) and a 5 second limit; the body is never read. 2xx is Reachable, 401 and 403 ReachableNeedsKey,
/// any other answer (a redirect included, it is not followed) Unknown; no answer (refused, blocked, timed out, TLS failure) Unreachable.
/// Only the kind of a failure is logged.
/// </summary>
/// <param name="httpClientFactory">Supplies the discovery client</param>
/// <param name="logger">Receives the kind of a failed probe</param>
public sealed class ProviderConnectivityProbe(IHttpClientFactory httpClientFactory, ILogger<ProviderConnectivityProbe> logger)
    : IProviderConnectivityProbe
{
    public const string HttpClientName = "llm-discovery";
    public const int TimeoutSeconds = 5;
    public const int MaxAnswerBytes = 64 * 1024;

    private const string ModelsPath = "models";

    public async Task<ProviderConnectivity> ProbeAsync(string baseUrl, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri))
        {
            return ProviderConnectivity.Unreachable;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(TimeoutSeconds));
        try
        {
            using var client = httpClientFactory.CreateClient(HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri, ModelsPath));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            return Classify(response.StatusCode);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The catalog endpoint on {Host} did not answer ({ExceptionType})", baseUri.Host, exception.GetType().Name);
            return ProviderConnectivity.Unreachable;
        }
    }

    private static ProviderConnectivity Classify(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => ProviderConnectivity.ReachableNeedsKey,
        >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices => ProviderConnectivity.Reachable,
        _ => ProviderConnectivity.Unknown,
    };
}
