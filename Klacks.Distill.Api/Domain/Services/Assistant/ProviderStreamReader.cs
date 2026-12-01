// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Reads one streaming provider call to its end: it separates the three token kinds the providers emit (tool-call deltas, the
/// tool-call end marker and plain content), accumulates the first two and yields only the content tokens to the caller.
/// A transient failure (rate limit, overload) is retried internally, but only while nothing of this call has reached the caller,
/// because a retry after a yielded token would duplicate it. One instance reads exactly one provider call: Accumulator,
/// HasToolEnd, Failed, Cause (the exception of a failed call, never logged) and Cancelled describe the call the enumeration just finished and are only valid after it ends.
/// Ported from Klacks.Api without the placeholder echo filter; logs only exception types and model id, never provider text.
/// @param logger - Receives skipped-token and failure notices (exception type only)
/// @param timeProvider - Clock for the retry backoff; the system clock when omitted
/// </summary>

using System.Runtime.CompilerServices;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Logging;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Api.Domain.Services.Assistant;

internal sealed class ProviderStreamReader(ILogger logger, TimeProvider? timeProvider = null)
{
    private const string ToolCallIndexProperty = "index";
    private const string ToolCallNameProperty = "name";
    private const string ToolCallArgumentsProperty = "arguments";

    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    internal StreamAccumulator Accumulator { get; private set; } = new(logger);

    internal bool HasToolEnd { get; private set; }

    internal bool Failed { get; private set; }

    internal bool Cancelled { get; private set; }

    internal Exception? Cause { get; private set; }

    internal async IAsyncEnumerable<string> ReadAsync(
        ILLMProvider provider,
        LLMProviderRequest request,
        string modelId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var transientAttempt = 0;

        while (true)
        {
            Accumulator = new StreamAccumulator(logger);
            HasToolEnd = false;
            Cause = null;
            var streamFailed = false;
            var streamFailureTransient = false;
            var contentEmitted = false;
            var enumerator = provider.ProcessStreamAsync(request, cancellationToken).GetAsyncEnumerator(cancellationToken);

            try
            {
                while (true)
                {
                    string token;
                    try
                    {
                        if (!await enumerator.MoveNextAsync())
                        {
                            break;
                        }

                        token = enumerator.Current;
                    }
                    catch (Exception) when (cancellationToken.IsCancellationRequested)
                    {
                        Cancelled = true;
                        break;
                    }
                    catch (Exception ex)
                    {
                        logger.LogError("Streaming provider error for model {ModelId}: {ExceptionType}", modelId.ForLog(), ex.GetType().Name);
                        streamFailed = true;
                        Cause = ex;
                        streamFailureTransient = ex is ITransientProviderFailure { IsTransient: true };
                        break;
                    }

                    if (cancellationToken.IsCancellationRequested)
                    {
                        Cancelled = true;
                        break;
                    }

                    if (token.StartsWith(LLMStreamingTokens.ToolCallPrefix, StringComparison.Ordinal))
                    {
                        AppendToolCallDelta(token);
                    }
                    else if (token == LLMStreamingTokens.ToolCallEnd)
                    {
                        HasToolEnd = true;
                    }
                    else if (token.Length > 0)
                    {
                        Accumulator.AppendContent(token);
                        contentEmitted = true;
                        yield return token;
                    }
                }
            }
            finally
            {
                await enumerator.DisposeAsync();
            }

            if (Cancelled || cancellationToken.IsCancellationRequested)
            {
                Cancelled = true;
                yield break;
            }

            if (!streamFailed)
            {
                yield break;
            }

            if (!contentEmitted && streamFailureTransient && transientAttempt < LLMRetryConstants.MaxTransientRetries)
            {
                transientAttempt++;
                logger.LogWarning(
                    "Transient streaming provider error (attempt {Attempt}/{Max}), retrying",
                    transientAttempt, LLMRetryConstants.MaxTransientRetries);
                try
                {
                    await Task.Delay(LLMRetryConstants.GetRetryDelay(transientAttempt), _timeProvider, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    Cancelled = true;
                    yield break;
                }

                continue;
            }

            Failed = true;
            yield break;
        }
    }

    private void AppendToolCallDelta(string token)
    {
        var toolJson = token[LLMStreamingTokens.ToolCallPrefix.Length..];
        try
        {
            var toolData = JsonSerializer.Deserialize<JsonElement>(toolJson);
            var index = toolData.TryGetProperty(ToolCallIndexProperty, out var idx) ? idx.GetInt32() : 0;
            var name = toolData.TryGetProperty(ToolCallNameProperty, out var n) ? n.GetString() : null;
            var args = toolData.TryGetProperty(ToolCallArgumentsProperty, out var a) ? a.GetString() : null;
            Accumulator.AppendToolCallDelta(index, name, args);
        }
        catch (Exception ex)
        {
            logger.LogWarning("Failed to parse a tool-call delta from a streaming token, token skipped: {ExceptionType}", ex.GetType().Name);
        }
    }
}
