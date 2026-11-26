// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// What the distiller and the bulk pre-check share about a failed LLM call: which exceptions mean a transport failure, and the
/// one probe of the provider that tells a bad message from an unusable provider. The probe result carries no token counts.
/// </summary>
internal static class LlmCallGuard
{
    internal static bool IsTransportFailure(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException or TimeoutException
        || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    internal static async Task<bool> ProviderWorksAsync(ConfiguredLlm llm, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var probe = await llm.Provider.TestModelAsync(llm.ApiModelId);
            return probe is { Passed: true };
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
