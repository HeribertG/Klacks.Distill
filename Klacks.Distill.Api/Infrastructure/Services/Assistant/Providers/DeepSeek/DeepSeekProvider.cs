// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// LLM provider for DeepSeek API (OpenAI-compatible tools format).
/// Includes parameter normalization for malformed DeepSeek function call outputs and two layers of
/// protection for a forced tool call. DeepSeek's thinking models refuse tool_choice=required with
/// "Thinking mode does not support this tool_choice", so a request that forces a tool call turns
/// thinking off for that one request, which the API then accepts. The older one-shot fallback (retry
/// once with auto) stays as the net for a refusal that is not about thinking; with the pre-emptive
/// switch it is no longer reached for the thinking refusal itself.
/// Turning thinking off is scoped to forced requests on purpose: tool_choice is only forced on a
/// mutation, navigation, pending-confirmation or recipe-step turn, and those are parameter-collecting
/// steps whose answer is a tool call, not a line of reasoning. An unforced turn keeps thinking exactly
/// as configured, so no ordinary answer loses quality and no cost profile changes. The one other way to
/// turn thinking off is a caller that sends ThinkingBudgetConstants.Disabled (greeting, recipe confirmation
/// and ask steps, empty-answer recovery, speech/transcription helpers): those want a short plain answer.
/// </summary>

using System.Collections.Concurrent;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Base;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Shared;
using LLMFunction = Klacks.Distill.Api.Domain.Models.Assistant.LLMFunction;
using LLMModelDiscovery = Klacks.Distill.Api.Domain.Models.Assistant.LLMModelDiscovery;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Logging;
using Klacks.Distill.Api.Domain.Enums;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.DeepSeek;

public class DeepSeekProvider : BaseHttpProvider
{
    private const string ToolChoiceAuto = "auto";
    private const string ToolChoiceUnsupportedErrorMarker = "does not support this tool_choice";
    private const string ThinkingTypeDisabled = "disabled";

    private readonly bool _disableThinking;
    private int _thinkingDisabledLogged;
    private int _thinkingDisabledForForcingLogged;

    private static readonly ConcurrentDictionary<string, byte> ModelsRejectingRequiredToolChoice = new(StringComparer.OrdinalIgnoreCase);

    public override string ProviderId => _providerConfig!.ProviderId;

    public override string ProviderName => _providerConfig!.ProviderName;

    public override bool SupportsStreaming => true;

    // DeepSeek passes tool_choice through to its OpenAI-style API; thinking models reject "required",
    // which is why a forced request sends thinking disabled and the one-shot fallback remains behind it.
    public override bool SupportsToolChoice => true;

    // Measured 2026-09-19: thinking:{"type":"disabled"} together with tool_choice=required answers 200
    // with a tool call, while the same request in thinking mode answers 400 "Thinking mode does not
    // support this tool_choice". The declaration is unconditional because the API exposes no way to ask
    // whether the model about to run is a thinking model, and disabling thinking on a model that has none
    // is accepted and has no effect.
    public override ForcedToolChoiceSupport ResolveForcedToolChoiceSupport(LLMProviderRequest request) =>
        ForcedToolChoiceSupport.RequiresThinkingDisabled;

    // DeepSeek bills a context-cache hit at roughly a tenth of the miss rate, well below the 0.5
    // default that covers OpenAI-style caching.
    protected override decimal CacheReadRateMultiplier => 0.1m;

    // Verified against the DeepSeek API, which documents stream_options.include_usage.
    protected override bool SupportsStreamUsage => true;

    public DeepSeekProvider(HttpClient httpClient, ILogger<DeepSeekProvider> logger, IConfiguration configuration)
        : base(httpClient, logger)
    {
        _disableThinking = bool.TryParse(configuration[DeepSeekProviderConfigKeys.DisableThinking], out var disableThinking) && disableThinking;
    }

    public override async Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return CreateErrorResponse($"{ProviderName} provider is not enabled");
        }

        if (IsRequiredApiKeyMissing)
        {
            return CreateErrorResponse("The provider for the selected model is not available.");
        }

        var toolChoice = ResolveToolChoice(request);

        try
        {
            return await ProcessCoreAsync(request, toolChoice, cancellationToken);
        }
        catch (InvalidOperationException ex) when (IsRequiredToolChoice(toolChoice) && IsToolChoiceRejection(ex))
        {
            _logger.LogWarning(
                "{Provider} rejected tool_choice=required (thinking mode, model {Model}); retrying once with auto",
                ProviderName, request.ModelId);
            RememberRequiredToolChoiceRejection(request.ModelId);

            try
            {
                return await ProcessCoreAsync(request, ToolChoiceAuto, cancellationToken);
            }
            catch (Exception retryEx)
            {
                _logger.LogError("Error processing {Provider} request after tool_choice fallback: {ExceptionType}", ProviderName, retryEx.GetType().Name);
                return CreateErrorResponse($"{ProviderName}: {retryEx.Message}");
            }
        }
        catch (LLMProviderHttpException ex) when (ex.IsExpected)
        {
            _logger.LogDebug(
                "{Provider} chat request skipped ({Reason}, {StatusCode})",
                ProviderName,
                ex.IsTransient ? "transient upstream error" : "model not chat-completions compatible",
                ex.StatusCode);
            return CreateErrorResponse($"{ProviderName}: {ex.Message}");
        }
        catch (Exception ex)
        {
            _logger.LogError("Error processing {Provider} request: {ExceptionType}", ProviderName, ex.GetType().Name);
            return CreateErrorResponse($"{ProviderName}: {ex.Message}");
        }
    }

    private string? ResolveToolChoice(LLMProviderRequest request)
    {
        if (!_disableThinking
            && IsRequiredToolChoice(request.ToolChoice)
            && !string.IsNullOrWhiteSpace(request.ModelId)
            && ModelsRejectingRequiredToolChoice.ContainsKey(request.ModelId))
        {
            return ToolChoiceAuto;
        }

        return request.ToolChoice;
    }

    private void RememberRequiredToolChoiceRejection(string? modelId)
    {
        if (_disableThinking || string.IsNullOrWhiteSpace(modelId))
        {
            return;
        }

        if (ModelsRejectingRequiredToolChoice.TryAdd(modelId, 0))
        {
            _logger.LogInformation(
                "Model {Model} rejects tool_choice=required; using auto from now on", modelId);
        }
    }

    /// <summary>
    /// The thinking block for this request, or null to leave the field out entirely. Keyed on the
    /// REQUESTED tool choice, never on the one ResolveToolChoice returns: that value can already have been
    /// downgraded to auto, and reading it would turn "the turn wants a tool call" into "thinking stays on",
    /// which is the very combination the API rejects.
    /// </summary>
    /// <remarks>
    /// A ThinkingBudgetTokens of 0 is the caller's documented "disable thinking entirely" and is honoured
    /// the same way: DeepSeek has no budget, only on/off, so any other value leaves the model default.
    /// </remarks>
    /// <param name="request">The request about to be sent; its ToolChoice and ThinkingBudgetTokens are read</param>
    private OpenAIThinkingOptions? ResolveThinking(LLMProviderRequest request)
    {
        if (_disableThinking)
        {
            if (Interlocked.Exchange(ref _thinkingDisabledLogged, 1) == 0)
            {
                _logger.LogInformation("Thinking disabled by configuration.");
            }

            return new OpenAIThinkingOptions { Type = ThinkingTypeDisabled };
        }

        if (request.ThinkingBudgetTokens == ThinkingBudgetConstants.Disabled)
        {
            return new OpenAIThinkingOptions { Type = ThinkingTypeDisabled };
        }

        if (!IsRequiredToolChoice(request.ToolChoice)
            || ResolveForcedToolChoiceSupport(request) != ForcedToolChoiceSupport.RequiresThinkingDisabled)
        {
            return null;
        }

        if (Interlocked.Exchange(ref _thinkingDisabledForForcingLogged, 1) == 0)
        {
            _logger.LogInformation("Thinking disabled for this request because it forces a tool call.");
        }

        return new OpenAIThinkingOptions { Type = ThinkingTypeDisabled };
    }

    private async Task<LLMProviderResponse> ProcessCoreAsync(
        LLMProviderRequest request, string? toolChoice, CancellationToken cancellationToken)
    {
        var deepSeekRequest = new OpenAIToolsRequest
        {
            Model = request.ModelId,
            Messages = BuildMessages(request),
            Temperature = ResolveTemperature(request),
            MaxTokens = request.MaxTokens,
            Tools = BuildTools(request.AvailableFunctions),
            ToolChoice = request.AvailableFunctions.Any() ? (toolChoice ?? ToolChoiceAuto) : null,
            Stop = LLMStopSequences.Merge(request.StopSequences),
            Thinking = ResolveThinking(request)
        };

        var endpoint = "chat/completions";
        var deepSeekResponse = await PostJsonAsync<OpenAIToolsRequest, OpenAIResponse>(endpoint, deepSeekRequest, request.ModelId, cancellationToken);

        if (deepSeekResponse?.Choices == null || !deepSeekResponse.Choices.Any())
        {
            return CreateErrorResponse($"Invalid response from {ProviderName}");
        }

        var choice = deepSeekResponse.Choices.First();
        var hasToolCalls = choice.Message?.ToolCalls != null && choice.Message.ToolCalls.Any();
        var rawContent = choice.Message?.GetContentString();
        var rawReasoning = choice.Message?.ReasoningContent;
        _logger.LogInformation(
            "DeepSeek raw channels: hasToolCalls={HasToolCalls}, finish_reason={FinishReason}, " +
            "content ({ContentLength} chars), reasoning_content ({ReasoningLength} chars)",
            hasToolCalls, choice.FinishReason, rawContent.LengthForLog(), rawReasoning.LengthForLog());
        var answer = ReasoningContentResolver.Resolve(rawContent, rawReasoning, hasToolCalls);
        ReasoningChannelLog.Write(
            _logger, ProviderName, request.ModelId, rawReasoning, answer.ReasoningWithoutContent, choice.FinishReason);
        var result = new LLMProviderResponse
        {
            Content = answer.Content,
            ReasoningWithoutContent = answer.ReasoningWithoutContent,
            Success = true,
            Usage = BuildUsageFromCounters(request, new OpenAIUsageResponse
            {
                PromptTokens = deepSeekResponse.Usage?.PromptTokens ?? 0,
                CompletionTokens = deepSeekResponse.Usage?.CompletionTokens ?? 0,
                PromptCacheHitTokens = deepSeekResponse.Usage?.PromptCacheHitTokens ?? 0,
                PromptCacheMissTokens = deepSeekResponse.Usage?.PromptCacheMissTokens ?? 0
            })
        };

        if (hasToolCalls)
        {
            foreach (var toolCall in choice.Message!.ToolCalls!)
            {
                if (toolCall.Function != null)
                {
                    result.FunctionCalls.Add(new LLMFunctionCall
                    {
                        FunctionName = toolCall.Function.Name,
                        Parameters = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(
                            toolCall.Function.Arguments,
                            GetJsonSerializerOptions()
                        ) ?? new Dictionary<string, object>()
                    });
                }
            }

            NormalizeMalformedParameters(result.FunctionCalls, request.AvailableFunctions);
        }

        return result;
    }

    private static bool IsRequiredToolChoice(string? toolChoice) =>
        string.Equals(toolChoice, MutationGuardConstants.ToolChoiceRequired, StringComparison.OrdinalIgnoreCase);

    private static bool IsToolChoiceRejection(Exception ex) =>
        ex.Message.Contains(ToolChoiceUnsupportedErrorMarker, StringComparison.OrdinalIgnoreCase);

    public override async IAsyncEnumerable<string> ProcessStreamAsync(
        LLMProviderRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            throw new InvalidOperationException($"{ProviderName} provider is not enabled");
        }

        if (IsRequiredApiKeyMissing)
        {
            throw new InvalidOperationException("The provider for the selected model is not available.");
        }

        var toolChoice = ResolveToolChoice(request);
        var source = StreamCoreAsync(request, toolChoice, cancellationToken).GetAsyncEnumerator(cancellationToken);
        var downgraded = false;
        var rejectedWithBadRequest = false;
        var anyChunkYielded = false;

        try
        {
            while (true)
            {
                bool moved;
                try
                {
                    moved = await source.MoveNextAsync();
                }
                catch (InvalidOperationException ex) when (!downgraded && !anyChunkYielded && IsRequiredToolChoice(toolChoice))
                {
                    rejectedWithBadRequest = ex is LLMProviderHttpException { StatusCode: HttpStatusCode.BadRequest };
                    _logger.LogWarning(
                        "{Provider} stream rejected tool_choice=required (model {Model}); retrying once with auto",
                        ProviderName, request.ModelId);
                    await source.DisposeAsync();
                    source = StreamCoreAsync(request, ToolChoiceAuto, cancellationToken).GetAsyncEnumerator(cancellationToken);
                    downgraded = true;
                    continue;
                }

                if (!moved)
                {
                    break;
                }

                if (downgraded && !anyChunkYielded && rejectedWithBadRequest)
                {
                    RememberRequiredToolChoiceRejection(request.ModelId);
                }

                anyChunkYielded = true;
                yield return source.Current;
            }
        }
        finally
        {
            await source.DisposeAsync();
        }
    }

    private async IAsyncEnumerable<string> StreamCoreAsync(
        LLMProviderRequest request,
        string? toolChoice,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var deepSeekRequest = new OpenAIToolsRequest
        {
            Model = request.ModelId,
            Messages = BuildMessages(request),
            Temperature = ResolveTemperature(request),
            MaxTokens = request.MaxTokens,
            Tools = BuildTools(request.AvailableFunctions),
            ToolChoice = request.AvailableFunctions.Any() ? (toolChoice ?? ToolChoiceAuto) : null,
            Stream = true,
            StreamOptions = ResolveStreamOptions(request),
            Stop = LLMStopSequences.Merge(request.StopSequences),
            Thinking = ResolveThinking(request)
        };

        var endpoint = "chat/completions";

        var reasoningBuffer = new StringBuilder();
        var sawContent = false;
        var sawToolCall = false;
        string? finishReason = null;
        OpenAIUsageResponse? streamUsage = null;

        await foreach (var rawJson in PostStreamAsync(endpoint, deepSeekRequest, cancellationToken))
        {
            OpenAIStreamChunk? chunk;
            try
            {
                chunk = JsonSerializer.Deserialize<OpenAIStreamChunk>(rawJson, GetJsonSerializerOptions());
            }
            catch (JsonException)
            {
                _logger.LogDebug("{Provider} skipped a stream chunk that is not valid JSON", ProviderName);
                continue;
            }

            // The usage chunk arrives last and carries an empty choices array, so it must be picked
            // up before the guard below skips it.
            if (chunk?.Usage != null)
            {
                streamUsage = chunk.Usage;
            }

            if (chunk?.Choices == null || chunk.Choices.Count == 0)
            {
                continue;
            }

            var choice = chunk.Choices[0];
            var delta = choice.Delta;

            if (!string.IsNullOrEmpty(delta?.Content))
            {
                sawContent = true;
                yield return delta!.Content!;
            }

            if (!string.IsNullOrEmpty(delta?.ReasoningContent))
            {
                reasoningBuffer.Append(delta!.ReasoningContent);
            }

            if (delta?.ToolCalls != null)
            {
                sawToolCall = true;
                foreach (var tc in delta.ToolCalls)
                {
                    var tcJson = JsonSerializer.Serialize(new
                    {
                        toolCall = true,
                        index = tc.Index,
                        name = tc.Function?.Name,
                        arguments = tc.Function?.Arguments
                    }, GetJsonSerializerOptions());
                    yield return $"{LLMStreamingTokens.ToolCallPrefix}{tcJson}";
                }
            }

            finishReason = choice.FinishReason ?? finishReason;
            if (choice.FinishReason == "tool_calls")
            {
                yield return LLMStreamingTokens.ToolCallEnd;
            }
        }

        ReasoningChannelLog.Write(
            _logger, ProviderName, request.ModelId, reasoningBuffer.ToString(),
            !sawContent && !sawToolCall && reasoningBuffer.Length > 0, finishReason);

        if (streamUsage != null)
        {
            LogCacheTelemetry(streamUsage, request);
            request.OnStreamUsage?.Invoke(BuildUsageFromCounters(request, streamUsage));
        }
    }

    public override async Task<bool> ValidateApiKeyAsync(string apiKey)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_httpClient.BaseAddress!, "models"));
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(JwtBearerDefaults.AuthenticationScheme, apiKey);

            var response = await _httpClient.SendAsync(request);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("{Provider} API key validation failed with {ExceptionType}", GetType().Name, ex.GetType().Name);
            return false;
        }
    }

    public override Task<List<LLMModelDiscovery>?> GetAvailableModelsAsync() => GetModelsFromOpenAIApiAsync();

    private List<OpenAIMessage> BuildMessages(LLMProviderRequest request)
    {
        var messages = new List<OpenAIMessage>();

        if (!string.IsNullOrEmpty(request.EffectiveSystemPrompt))
        {
            messages.Add(new OpenAIMessage { Role = "system", Content = request.EffectiveSystemPrompt });
        }

        foreach (var msg in request.ConversationHistory)
        {
            messages.Add(new OpenAIMessage { Role = msg.Role, Content = msg.Content });
        }

        messages.Add(OpenAIUserMessageFactory.Create(request.Message, request.ImagePng));

        return messages;
    }

    private void NormalizeMalformedParameters(List<LLMFunctionCall> calls, List<LLMFunction> functions)
    {
        foreach (var call in calls)
        {
            var funcDef = functions.FirstOrDefault(f => f.Name == call.FunctionName);
            if (funcDef == null || funcDef.Parameters.Count == 0) continue;

            var expectedNames = funcDef.Parameters.Keys.ToList();

            if (call.Parameters.Keys.Any(k => expectedNames.Contains(k, StringComparer.OrdinalIgnoreCase)))
                continue;

            var rawValue = string.Join(", ", call.Parameters.Values.Select(v => v?.ToString() ?? ""));
            if (string.IsNullOrWhiteSpace(rawValue)) continue;

            var normalized = ExtractParametersFromString(rawValue, expectedNames);
            if (normalized.Count > 0)
            {
                _logger.LogInformation(
                    "Normalized malformed parameters for {Function}: {ParamCount} params extracted from raw string",
                    call.FunctionName, normalized.Count);
                call.Parameters = normalized;
            }
        }
    }

    private static readonly Dictionary<string, string[]> ParameterAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["firstName"] = ["Vorname", "First Name"],
        ["lastName"] = ["Nachname", "Last Name"],
        ["email"] = ["E-Mail", "Email-Adresse", "Mail"],
        ["userId"] = ["User-ID", "Benutzer-ID", "BenutzerID"],
        ["groupNames"] = ["Gruppenname", "Gruppennamen", "Group Name", "Group Names"],
        ["name"] = ["Name", "Bezeichnung"],
        ["script"] = ["Script", "Skript", "Code"],
    };

    private static Dictionary<string, object> ExtractParametersFromString(string raw, List<string> expectedNames)
    {
        var result = new Dictionary<string, object>();

        foreach (var paramName in expectedNames)
        {
            var patterns = new List<string> { Regex.Escape(paramName) };
            if (ParameterAliases.TryGetValue(paramName, out var aliases))
            {
                patterns.AddRange(aliases.Select(Regex.Escape));
            }

            var pattern = $@"(?:{string.Join("|", patterns)})\s*[:=]\s*(?:'([^']+)'|""([^""]+)""|(\S[^,\n]*))";
            var match = Regex.Match(raw, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                var value = match.Groups[1].Success ? match.Groups[1].Value :
                            match.Groups[2].Success ? match.Groups[2].Value :
                            match.Groups[3].Value;
                result[paramName] = value.Trim();
            }
        }

        return result;
    }

    private List<OpenAITool>? BuildTools(List<LLMFunction> functions)
    {
        if (!functions.Any())
        {
            return null;
        }

        return functions.Select(f => new OpenAITool
        {
            Type = "function",
            Function = new OpenAIToolFunction
            {
                Name = f.Name,
                Description = f.Description,
                Parameters = new OpenAIToolFunctionParameters
                {
                    Type = "object",
                    Properties = f.Parameters,
                    Required = f.RequiredParameters.Any() ? f.RequiredParameters : null
                }
            }
        }).ToList();
    }
}
