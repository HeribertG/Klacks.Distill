// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Security;

namespace Klacks.Distill.Api.Infrastructure.Llm;

/// <summary>
/// Handler of the model update client that records the status (or the failure) of each request into the observation of the current
/// asynchronous flow (<see cref="Current"/>, set by the caller right before a model test). Handlers are pooled and shared, so the state
/// lives in the flow, never on the handler. The last request of a flow wins.
/// </summary>
public sealed class ResponseObservingHandler : DelegatingHandler
{
    public static readonly AsyncLocal<ResponseObservation?> Current = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var observation = Current.Value;
        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            if (observation is not null)
            {
                (observation.StatusCode, observation.Failed, observation.Cancelled, observation.Blocked) = (response.StatusCode, false, false, false);
            }

            return response;
        }
        catch (Exception exception) when (observation is not null)
        {
            (observation.StatusCode, observation.Failed, observation.Cancelled) = (null, true, exception is OperationCanceledException);
            observation.Blocked = exception.InnerException is PrivateNetworkAccessBlockedException;
            throw;
        }
    }
}
