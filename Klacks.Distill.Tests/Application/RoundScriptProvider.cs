// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A streaming provider double that plays one scripted round per call and records a copy of every request. An item of a round is a
/// token (a string), an exception to throw, a usage report handed to the request (<see cref="LLMUsage"/>) or a wait that ends when
/// the call is cancelled (a <see cref="Func{CancellationToken, Task}"/>). When the rounds run out the last one is played again.
/// </summary>
/// <param name="rounds">One list of items per call</param>
internal sealed class RoundScriptProvider(params IReadOnlyList<object>[] rounds) : ILLMProvider
{
    internal List<RecordedRequest> Requests { get; } = [];

    public string ProviderId => "round-script";

    public string ProviderName => "round-script";

    public bool IsEnabled => true;

    public bool SupportsStreaming => true;

    public void Configure(Klacks.Distill.Api.Domain.Models.Assistant.LLMProvider providerConfig)
    {
    }

    public Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<bool> ValidateApiKeyAsync(string apiKey) => Task.FromResult(true);

    public async IAsyncEnumerable<string> ProcessStreamAsync(
        LLMProviderRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var round = rounds[Math.Min(Requests.Count, rounds.Length - 1)];
        Requests.Add(RecordedRequest.Copy(request));
        await Task.Yield();

        foreach (var item in round)
        {
            switch (item)
            {
                case Exception exception:
                    throw exception;
                case LLMUsage usage:
                    request.OnStreamUsage?.Invoke(usage);
                    break;
                case Func<CancellationToken, Task> wait:
                    await wait(cancellationToken);
                    break;
                default:
                    yield return (string)item;
                    break;
            }
        }
    }

    internal static string ToolCall(string name, string argumentsJson, int index = 0) =>
        LLMStreamingTokens.ToolCallPrefix + JsonSerializer.Serialize(new { index, name, arguments = argumentsJson });
}
