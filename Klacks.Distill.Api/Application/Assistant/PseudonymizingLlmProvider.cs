// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The wrap point around the provider of the assistant's model. It restores what comes back: the content of an answer (the whole
/// answer, or each streamed chunk through a restorer of its own per call) gets its real values back, while tool-call markers and the
/// arguments of a call pass unchanged, because the turn service restores the arguments once the call is assembled and decides there
/// whether a forged token refuses it. It does not pseudonymise the request: the turn service has already done that once for every raw
/// input, and a second pass would neutralise the tokens of this very turn. A request with an image is refused, as an image cannot be
/// masked. As a second net it looks over the final request (the last message and the history, not the system prompt) for a value the
/// session would still mask, in text that is neither Distill's own words nor tokens, and refuses the request with a fixed text when it
/// finds one: nothing is sent. A stream that fails or is cancelled releases no held text. Every member of the provider interface is forwarded explicitly,
/// default members included, so none silently falls back to its default. Only the assistant's resolver builds it.
/// @param inner - The provider that makes the real call
/// @param session - The masking session of this turn
/// </summary>

using System.Runtime.CompilerServices;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Assistant;

public sealed class PseudonymizingLlmProvider(ILLMProvider inner, IPseudonymSession session) : ILLMProvider
{
    public string ProviderId => inner.ProviderId;

    public string ProviderName => inner.ProviderName;

    public bool IsEnabled => inner.IsEnabled;

    public bool SupportsStreaming => inner.SupportsStreaming;

    public bool SupportsToolChoice => inner.SupportsToolChoice;

    public ForcedToolChoiceSupport ResolveForcedToolChoiceSupport(LLMProviderRequest request) =>
        inner.ResolveForcedToolChoiceSupport(request);

    public void Configure(Domain.Models.Assistant.LLMProvider providerConfig) => inner.Configure(providerConfig);

    public Task<bool> ValidateApiKeyAsync(string apiKey) => inner.ValidateApiKeyAsync(apiKey);

    public int GetEffectiveInputTokenLimit(Domain.Models.Assistant.LLMModel model) => inner.GetEffectiveInputTokenLimit(model);

    public Task<List<Domain.Models.Assistant.LLMModelDiscovery>?> GetAvailableModelsAsync() => inner.GetAvailableModelsAsync();

    public Task<Domain.Models.Assistant.LLMModelTestResult> TestModelAsync(string apiModelId, string? supportedParameters = null) =>
        inner.TestModelAsync(apiModelId, supportedParameters);

    public async Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default)
    {
        if (request.ImagePng is not null)
        {
            return new LLMProviderResponse { Success = false, Error = PseudonymDefaults.ImageRefusedError };
        }

        if (HoldsUnmaskedValue(request))
        {
            return new LLMProviderResponse { Success = false, Error = PseudonymDefaults.UnmaskedValueRefusedError };
        }

        var response = await inner.ProcessAsync(request, cancellationToken);
        response.Content = session.RestoreText(response.Content);
        return response;
    }

    public async IAsyncEnumerable<string> ProcessStreamAsync(
        LLMProviderRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (request.ImagePng is not null)
        {
            throw new InvalidOperationException(PseudonymDefaults.ImageRefusedError);
        }

        if (HoldsUnmaskedValue(request))
        {
            throw new PseudonymRefusedException();
        }

        var restorer = session.CreateStreamRestorer();
        await foreach (var token in inner.ProcessStreamAsync(request, cancellationToken))
        {
            foreach (var output in restorer.Push(token))
            {
                yield return output;
            }
        }

        foreach (var output in restorer.Flush())
        {
            yield return output;
        }
    }

    private bool HoldsUnmaskedValue(LLMProviderRequest request) =>
        session.IsActive
        && (session.ContainsUnmaskedValue(AssistantNetText.Prepare(request.Message))
            || request.ConversationHistory.Any(message => session.ContainsUnmaskedValue(AssistantNetText.Prepare(message.Content))));
}
