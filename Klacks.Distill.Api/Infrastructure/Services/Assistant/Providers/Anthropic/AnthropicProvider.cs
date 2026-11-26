// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// LLM provider for the Anthropic Messages API with SSE streaming and prompt-caching support.
/// Streaming yields text deltas immediately; tool-call JSON is accumulated per block index and
/// emitted as a NUL-prefixed TOOL token so the shared function-execution layer can reconstruct
/// function calls. Prompt-caching is enabled via the anthropic-beta header; the system prompt is
/// split into up to two content blocks — the stable segment (request.SystemPrompt) carries
/// ephemeral cache_control so Anthropic can reuse the KV cache across turns, while the volatile
/// segment (request.VolatileSystemPrompt) is appended uncached so a per-turn change there never
/// invalidates the cached stable prefix.
/// </summary>

using System.Net.Http.Headers;
using System.Net.Mime;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Logging;
using LLMFunction = Klacks.Distill.Api.Domain.Models.Assistant.LLMFunction;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Shared;

namespace Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Anthropic;

public class AnthropicProvider : ILLMProvider
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<AnthropicProvider> _logger;
    private readonly IConfiguration _configuration;

    private const string AnthropicVersionHeader = "anthropic-version";
    private const string AnthropicBetaHeader = "anthropic-beta";
    private const string PromptCachingBeta = "prompt-caching-2024-07-31";

    // Claude models only accept their nominal 1M context window when the "context-1m" beta header is
    // sent. We currently send only the prompt-caching beta, so the API enforces the standard 200k input
    // limit regardless of the model's configured context window. Flip this to true (and add the beta
    // token to the header) once 1M context is deliberately enabled — GetEffectiveInputTokenLimit then
    // reports the full window again.
    private const bool Enable1MContextBeta = false;
    private const int StandardMaxInputTokens = 200_000;

    // Cache-write is billed at 1.25x the base input rate for the 5-minute TTL that a bare
    // "ephemeral" cache_control yields; a 1-hour TTL would be 2x. Cache reads are 0.1x.
    // LLMModel carries only a single input rate, so the multipliers live here until it gains
    // dedicated cache columns.
    private const decimal CacheWriteRateMultiplier = 1.25m;
    private const decimal CacheReadRateMultiplier = 0.1m;

    private const string SseEventPrefix = "event: ";
    private const string SseDataPrefix = "data: ";
    private const string SseEventContentBlockDelta = "content_block_delta";
    private const string SseEventContentBlockStart = "content_block_start";
    private const string SseEventMessageStop = "message_stop";
    private const string SseEventMessageStart = "message_start";
    private const string SseEventMessageDelta = "message_delta";
    private const string DeltaTypeTextDelta = "text_delta";
    private const string DeltaTypeInputJsonDelta = "input_json_delta";
    private const string ContentBlockTypeToolUse = "tool_use";

    private const LLMParameterDefaultFamily ParameterDefaultFamily = LLMParameterDefaultFamily.Anthropic;

    private const string ModelTestPrompt = "Reply with 'ok'";
    private const int ModelTestMaxTokens = 5;
    private const double ModelTestTemperature = 0.0;
    private const int ModelTestTimeoutSeconds = 15;

    private string _apiKey = string.Empty;
    private Domain.Models.Assistant.LLMProvider? _providerConfig;

    public string ProviderId => _providerConfig!.ProviderId;

    public string ProviderName => _providerConfig!.ProviderName;

    public bool IsEnabled => _providerConfig!.IsEnabled;

    public bool SupportsStreaming => true;

    // Anthropic maps tool_choice=required to {"type":"any"}, which forces a tool call when tools exist.
    public bool SupportsToolChoice => true;

    // MapToolChoice turns "required" into {"type":"any"}, which the Messages API honours as it stands.
    // Extended thinking is the one mode that would refuse it, and this provider never requests it: the
    // AnthropicRequest built here carries no thinking block on any path, so none has to be suppressed.
    public ForcedToolChoiceSupport ResolveForcedToolChoiceSupport(LLMProviderRequest request) =>
        ForcedToolChoiceSupport.Native;

    private bool IsRequiredApiKeyMissing => (_providerConfig?.RequiresApiKey ?? true) && string.IsNullOrWhiteSpace(_apiKey);

    public AnthropicProvider(HttpClient httpClient, ILogger<AnthropicProvider> logger, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _logger = logger;
        _configuration = configuration;
    }

    public void Configure(Domain.Models.Assistant.LLMProvider providerConfig)
    {
        _providerConfig = providerConfig;
        _apiKey = providerConfig.ApiKey!;

        if (!string.IsNullOrEmpty(_apiKey))
        {
            _httpClient.DefaultRequestHeaders.Remove("x-api-key");
            _httpClient.DefaultRequestHeaders.Add("x-api-key", _apiKey);
            _httpClient.DefaultRequestHeaders.Remove(AnthropicVersionHeader);
            _httpClient.DefaultRequestHeaders.Add(AnthropicVersionHeader, providerConfig.ApiVersion!);
            _httpClient.DefaultRequestHeaders.Remove(AnthropicBetaHeader);
            _httpClient.DefaultRequestHeaders.Add(AnthropicBetaHeader, PromptCachingBeta);
        }

        _httpClient.BaseAddress = new Uri(providerConfig.BaseUrl!);
    }

    public int GetEffectiveInputTokenLimit(Domain.Models.Assistant.LLMModel model)
    {
        var nominal = model.ContextWindow > 0 ? model.ContextWindow : StandardMaxInputTokens;
        return Enable1MContextBeta ? nominal : Math.Min(nominal, StandardMaxInputTokens);
    }

    public async Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return new LLMProviderResponse
            {
                Success = false,
                Error = "Anthropic provider is not enabled"
            };
        }

        if (IsRequiredApiKeyMissing)
        {
            return new LLMProviderResponse
            {
                Success = false,
                Error = "The provider for the selected model is not available."
            };
        }

        try
        {
            var anthropicRequest = new AnthropicRequest
            {
                Model = request.ModelId,
                Messages = BuildMessages(request),
                System = BuildSystemContent(request.SystemPrompt, request.VolatileSystemPrompt),
                Temperature = ResolveTemperature(request),
                MaxTokens = request.MaxTokens,
                Tools = MapTools(request.AvailableFunctions),
                ToolChoice = MapToolChoice(request.ToolChoice, request.AvailableFunctions),
                StopSequences = LLMStopSequences.Merge(request.StopSequences)
            };

            var options = BuildSerializerOptions();
            var json = JsonSerializer.Serialize(anthropicRequest, options);
            using var requestContent = new StringContent(json, Encoding.UTF8, MediaTypeNames.Application.Json);
            var response = await _httpClient.PostAsync("messages", requestContent, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync(cancellationToken);
                var errorMessage = ExtractAnthropicErrorMessage(error, response.StatusCode);
                _logger.LogError("Anthropic API error for model {Model}: {StatusCode} ({ResponseLength} chars)", request.ModelId, response.StatusCode, error.LengthForLog());
                return new LLMProviderResponse
                {
                    Success = false,
                    Error = errorMessage
                };
            }

            var responseJson = await response.Content.ReadAsStringAsync(cancellationToken);
            var anthropicResponse = JsonSerializer.Deserialize<AnthropicResponse>(responseJson, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (anthropicResponse == null)
            {
                return new LLMProviderResponse
                {
                    Success = false,
                    Error = "Invalid response from Anthropic"
                };
            }

            var result = new LLMProviderResponse
            {
                Content = ExtractContent(anthropicResponse),
                Success = true,
                Usage = new LLMUsage
                {
                    InputTokens = anthropicResponse.Usage?.InputTokens ?? 0,
                    OutputTokens = anthropicResponse.Usage?.OutputTokens ?? 0,
                    CacheCreationInputTokens = anthropicResponse.Usage?.CacheCreationInputTokens ?? 0,
                    CacheReadInputTokens = anthropicResponse.Usage?.CacheReadInputTokens ?? 0,
                    Cost = CalculateCost(request, anthropicResponse.Usage)
                }
            };

            if (anthropicResponse.Usage != null)
            {
                LogCacheTelemetry("completion", anthropicResponse.Usage, request);
            }

            if (anthropicResponse.Content != null)
            {
                foreach (var content in anthropicResponse.Content)
                {
                    if (content.Type == ContentBlockTypeToolUse && content.Name != null)
                    {
                        result.FunctionCalls.Add(new LLMFunctionCall
                        {
                            FunctionName = content.Name,
                            Parameters = content.Input ?? new Dictionary<string, object>()
                        });
                    }
                }
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError("Error processing Anthropic request: {ExceptionType}", ex.GetType().Name);
            return new LLMProviderResponse
            {
                Success = false,
                Error = "Internal error processing request"
            };
        }
    }

    public async IAsyncEnumerable<string> ProcessStreamAsync(
        LLMProviderRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
            throw new InvalidOperationException("Anthropic provider is not enabled");

        if (IsRequiredApiKeyMissing)
            throw new InvalidOperationException("The provider for the selected model is not available.");

        var anthropicRequest = BuildStreamRequest(request);

        var options = BuildSerializerOptions();
        var response = await SendStreamRequestAsync(anthropicRequest, options, cancellationToken);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);

        var accumulator = new StreamEventAccumulator(options, _logger);

        while (!reader.EndOfStream && !cancellationToken.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (line == null) break;

            var (stopReading, text) = accumulator.ApplyLine(line);
            if (stopReading)
            {
                break;
            }

            if (text != null)
            {
                yield return text;
            }
        }

        _logger.LogInformation("Anthropic stream result: hasToolCalls={HasToolCalls} toolCallCount={ToolCallCount}",
            accumulator.HasToolCalls, accumulator.ToolCallCount);

        ReportStreamUsage(request, accumulator.Usage);

        foreach (var toolCallToken in accumulator.ToolCallTokens())
        {
            yield return toolCallToken;
        }

        if (accumulator.HasToolCalls)
            yield return LLMStreamingTokens.ToolCallEnd;
    }

    private AnthropicRequest BuildStreamRequest(LLMProviderRequest request) => new()
    {
        Model = request.ModelId,
        Messages = BuildMessages(request),
        System = BuildSystemContent(request.SystemPrompt, request.VolatileSystemPrompt),
        Temperature = ResolveTemperature(request),
        MaxTokens = request.MaxTokens,
        Tools = MapTools(request.AvailableFunctions),
        ToolChoice = MapToolChoice(request.ToolChoice, request.AvailableFunctions),
        Stream = true,
        StopSequences = LLMStopSequences.Merge(request.StopSequences)
    };

    /// <summary>
    /// Posts the streaming request and returns the response once its headers arrived; a non-success status is logged
    /// and thrown as an InvalidOperationException carrying the user-facing Anthropic error message.
    /// </summary>
    /// <param name="anthropicRequest">The request body, already built with Stream = true</param>
    /// <param name="options">Serializer options shared with the event parsing of the same stream</param>
    private async Task<HttpResponseMessage> SendStreamRequestAsync(
        AnthropicRequest anthropicRequest, JsonSerializerOptions options, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(anthropicRequest, options);
        _logger.LogInformation("Anthropic stream request: tool_choice={ToolChoice} toolCount={ToolCount}",
            anthropicRequest.ToolChoice == null ? "null" : "any", anthropicRequest.Tools?.Count ?? 0);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "messages")
        {
            Content = new StringContent(json, Encoding.UTF8, MediaTypeNames.Application.Json)
        };

        var response = await _httpClient.SendAsync(
            httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            var errorMessage = ExtractAnthropicErrorMessage(errorBody, response.StatusCode);
            _logger.LogError("Anthropic streaming API error for model {Model}: {StatusCode} ({ResponseLength} chars)", anthropicRequest.Model, response.StatusCode, errorBody.LengthForLog());
            throw new InvalidOperationException(errorMessage);
        }

        return response;
    }

    /// <summary>
    /// Logs the cache telemetry of a finished stream and hands its usage to the caller; does nothing when the stream
    /// never reported usage in a message_start event.
    /// </summary>
    /// <param name="streamUsage">Usage from message_start with the output count of the last message_delta, or null</param>
    private void ReportStreamUsage(LLMProviderRequest request, AnthropicUsage? streamUsage)
    {
        if (streamUsage != null)
        {
            LogCacheTelemetry("stream", streamUsage, request);

            request.OnStreamUsage?.Invoke(new LLMUsage
            {
                InputTokens = streamUsage.InputTokens,
                OutputTokens = streamUsage.OutputTokens,
                CacheCreationInputTokens = streamUsage.CacheCreationInputTokens,
                CacheReadInputTokens = streamUsage.CacheReadInputTokens,
                Cost = CalculateCost(request, streamUsage)
            });
        }
    }

    public async Task<bool> ValidateApiKeyAsync(string apiKey)
    {
        try
        {
            var testRequest = new
            {
                model = "claude-3-haiku-20240307",
                messages = new[] { new { role = "user", content = "Hi" } },
                max_tokens = 10
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages")
            {
                Content = new StringContent(JsonSerializer.Serialize(testRequest), Encoding.UTF8, MediaTypeNames.Application.Json)
            };
            request.Headers.Add("x-api-key", apiKey);
            request.Headers.Add(AnthropicVersionHeader, "2024-01-01");

            var response = await _httpClient.SendAsync(request);
            return response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.PaymentRequired;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("{Provider} API key validation failed with {ExceptionType}", GetType().Name, ex.GetType().Name);
            return false;
        }
    }

    public async Task<List<Domain.Models.Assistant.LLMModelDiscovery>?> GetAvailableModelsAsync()
    {
        if (IsRequiredApiKeyMissing)
            return null;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_httpClient.BaseAddress!, "models"));
            var response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
                return null;

            var json = await response.Content.ReadAsStringAsync();
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                PropertyNameCaseInsensitive = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };
            var result = JsonSerializer.Deserialize<AnthropicModelsResponse>(json, options);

            return result?.Data
                .Where(m => !string.IsNullOrWhiteSpace(m.Id))
                .Select(m => new Domain.Models.Assistant.LLMModelDiscovery(m.Id, m.DisplayName ?? m.Id))
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Failed to fetch models from Anthropic with {ExceptionType}", ex.GetType().Name);
            return null;
        }
    }

    public async Task<Domain.Models.Assistant.LLMModelTestResult> TestModelAsync(string apiModelId, string? supportedParameters = null)
    {
        if (IsRequiredApiKeyMissing)
        {
            return new Domain.Models.Assistant.LLMModelTestResult(
                apiModelId, apiModelId, false, "No API key configured", 0);
        }

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            var request = new LLMProviderRequest
            {
                ModelId = apiModelId,
                Message = ModelTestPrompt,
                MaxTokens = ModelTestMaxTokens,
                Temperature = ModelTestTemperature,
                SupportedParameters = supportedParameters
            };

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(ModelTestTimeoutSeconds));
            var response = await ProcessAsync(request, timeout.Token);
            stopwatch.Stop();

            return response.Success
                ? new Domain.Models.Assistant.LLMModelTestResult(
                    apiModelId, apiModelId, true, null, (int)stopwatch.ElapsedMilliseconds)
                : new Domain.Models.Assistant.LLMModelTestResult(
                    apiModelId, apiModelId, false, response.Error, (int)stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
        {
            stopwatch.Stop();
            return new Domain.Models.Assistant.LLMModelTestResult(
                apiModelId, apiModelId, false, $"Timeout after {ModelTestTimeoutSeconds}s", (int)stopwatch.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogWarning("Anthropic TestModelAsync failed for {ModelId} with {ExceptionType}", apiModelId, ex.GetType().Name);
            return new Domain.Models.Assistant.LLMModelTestResult(
                apiModelId, apiModelId, false, ex.Message, (int)stopwatch.ElapsedMilliseconds);
        }
    }

    private List<AnthropicMessage> BuildMessages(LLMProviderRequest request)
    {
        var messages = new List<AnthropicMessage>();

        foreach (var msg in request.ConversationHistory)
        {
            if (msg.Role != "system" && !string.IsNullOrWhiteSpace(msg.Content))
            {
                messages.Add(new AnthropicMessage { Role = msg.Role, Content = msg.Content });
            }
        }

        if (request.ImagePng is { Length: > 0 })
        {
            messages.Add(new AnthropicMessage
            {
                Role = "user",
                Content = new object[]
                {
                    new AnthropicImageBlock
                    {
                        Source = new AnthropicImageSource
                        {
                            Data = Convert.ToBase64String(request.ImagePng),
                        },
                    },
                    new AnthropicTextBlock
                    {
                        Text = string.IsNullOrWhiteSpace(request.Message) ? " " : request.Message,
                    },
                },
            });
        }
        else if (!string.IsNullOrWhiteSpace(request.Message))
        {
            messages.Add(new AnthropicMessage { Role = "user", Content = request.Message });
        }

        return messages;
    }

    private static object? BuildSystemContent(string? stableSystemPrompt, string? volatileSystemPrompt)
    {
        var blocks = new List<AnthropicSystemBlock>();

        if (!string.IsNullOrEmpty(stableSystemPrompt))
        {
            blocks.Add(new AnthropicSystemBlock
            {
                Type = "text",
                Text = stableSystemPrompt,
                CacheControl = new AnthropicCacheControl { Type = "ephemeral" }
            });
        }

        if (!string.IsNullOrEmpty(volatileSystemPrompt))
        {
            blocks.Add(new AnthropicSystemBlock
            {
                Type = "text",
                Text = volatileSystemPrompt
            });
        }

        return blocks.Count > 0 ? blocks.ToArray() : null;
    }

    /// <summary>
    /// Returns the temperature to send, or null when the model rejects the parameter and it must be
    /// omitted from the payload entirely.
    /// </summary>
    /// <param name="request">Carries the target model and any operator-declared parameter overrides</param>
    private static double? ResolveTemperature(LLMProviderRequest request) =>
        LLMModelParameterPolicy.IsSupported(
            ParameterDefaultFamily,
            request.ModelId,
            LLMModelParameterNames.Temperature,
            request.DeclaredParameterSupport)
            ? request.Temperature
            : null;

    private static List<object>? MapTools(List<LLMFunction> functions)
    {
        if (functions.Count == 0)
            return null;

        return functions.Select(f => (object)new AnthropicTool
        {
            Name = f.Name,
            Description = f.Description,
            InputSchema = new AnthropicInputSchema
            {
                Type = "object",
                Properties = f.Parameters,
                Required = f.RequiredParameters
            }
        }).ToList();
    }

    private static string ExtractContent(AnthropicResponse response)
    {
        if (response.Content == null || !response.Content.Any())
            return string.Empty;

        var textContents = response.Content
            .Where(c => c.Type == "text")
            .Select(c => c.Text ?? string.Empty);

        return string.Join("\n", textContents);
    }

    private static decimal CalculateCost(LLMProviderRequest request, AnthropicUsage? usage)
    {
        if (usage == null) return 0;

        var cacheWriteRate = request.CostPerCacheWriteToken
            ?? request.CostPerInputToken * CacheWriteRateMultiplier;
        var cacheReadRate = request.CostPerCacheReadToken
            ?? request.CostPerInputToken * CacheReadRateMultiplier;

        return (usage.InputTokens / 1000m * request.CostPerInputToken) +
               (usage.CacheCreationInputTokens / 1000m * cacheWriteRate) +
               (usage.CacheReadInputTokens / 1000m * cacheReadRate) +
               (usage.OutputTokens / 1000m * request.CostPerOutputToken);
    }

    private void LogCacheTelemetry(string phase, AnthropicUsage usage, LLMProviderRequest request)
    {
        var cacheableTokens = usage.CacheCreationInputTokens + usage.CacheReadInputTokens;
        var hitRatio = cacheableTokens == 0
            ? 0d
            : (double)usage.CacheReadInputTokens / cacheableTokens;

        if (cacheableTokens == 0 && usage.InputTokens > 0)
        {
            _logger.LogWarning(
                "Anthropic prompt-cache INACTIVE ({Phase}): model={Model} sent a cache_control block but the API " +
                "reported neither a write nor a read. The stable prefix ({Tokens} input tokens) is most likely below " +
                "the model's minimum cacheable length.",
                phase,
                request.ModelId,
                usage.InputTokens);
        }

        _logger.LogInformation(
            "Anthropic prompt-cache {Phase}: model={Model} stablePrefixChars={StableChars} volatileChars={VolatileChars} " +
            "cacheRead={CacheRead} cacheWrite={CacheWrite} uncachedInput={Uncached} output={Output} hitRatio={HitRatio:F2}",
            phase,
            request.ModelId,
            request.SystemPrompt.Length,
            request.VolatileSystemPrompt?.Length ?? 0,
            usage.CacheReadInputTokens,
            usage.CacheCreationInputTokens,
            usage.InputTokens,
            usage.OutputTokens,
            hitRatio);
    }

    private static JsonSerializerOptions BuildSerializerOptions() => new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static object? MapToolChoice(string? toolChoice, List<LLMFunction> availableFunctions)
    {
        if (string.IsNullOrEmpty(toolChoice) || !availableFunctions.Any())
            return null;

        return toolChoice == MutationGuardConstants.ToolChoiceRequired
            ? new { type = "any" }
            : null;
    }

    private string ExtractAnthropicErrorMessage(string responseJson, System.Net.HttpStatusCode statusCode)
    {
        try
        {
            var errorObj = JsonSerializer.Deserialize<JsonElement>(responseJson);

            if (errorObj.TryGetProperty("error", out var error))
            {
                if (error.TryGetProperty("message", out var message))
                {
                    var msg = message.GetString() ?? "";

                    if (msg.Contains("api key"))
                        return "Invalid Anthropic API key";

                    if (msg.Contains("max_tokens"))
                        return "max_tokens field required";

                    if (msg.Contains("anthropic-version"))
                        return "Invalid Anthropic API version";

                    return msg;
                }
            }
        }
        catch
        {
        }

        return statusCode switch
        {
            System.Net.HttpStatusCode.Unauthorized => "Invalid Anthropic API key",
            System.Net.HttpStatusCode.PaymentRequired => "Anthropic payment required",
            System.Net.HttpStatusCode.TooManyRequests => "Anthropic rate limit exceeded",
            System.Net.HttpStatusCode.NotFound => "Anthropic model not found",
            _ => $"Anthropic API error: {(int)statusCode}"
        };
    }

    /// <summary>
    /// Parses the SSE lines of one Anthropic stream: remembers the current event type, collects the usage of
    /// message_start (output count overwritten by message_delta) and accumulates tool-call JSON per block index in
    /// first-seen order. Blank and malformed data lines are skipped; the first data line of message_stop ends reading.
    /// </summary>
    /// <param name="options">Serializer options for the events and the emitted tool-call tokens</param>
    /// <param name="logger">Logger that reports skipped malformed events</param>
    private sealed class StreamEventAccumulator
    {
        private readonly JsonSerializerOptions _options;
        private readonly ILogger _logger;
        private readonly Dictionary<int, (string Name, StringBuilder Json)> _toolJsonAccumulators = new();
        private string? _currentEventType;

        public StreamEventAccumulator(JsonSerializerOptions options, ILogger logger)
        {
            _options = options;
            _logger = logger;
        }

        public bool HasToolCalls { get; private set; }

        public int ToolCallCount => _toolJsonAccumulators.Count;

        public AnthropicUsage? Usage { get; private set; }

        /// <summary>
        /// Applies one SSE line; returns whether reading must stop and the text delta to yield, if any.
        /// </summary>
        public (bool StopReading, string? Text) ApplyLine(string line)
        {
            if (line.StartsWith(SseEventPrefix, StringComparison.Ordinal))
            {
                _currentEventType = line[SseEventPrefix.Length..];
                return (false, null);
            }

            if (!line.StartsWith(SseDataPrefix, StringComparison.Ordinal))
                return (false, null);

            var data = line[SseDataPrefix.Length..];
            if (string.IsNullOrWhiteSpace(data)) return (false, null);

            if (_currentEventType == SseEventMessageStop)
            {
                return (true, null);
            }

            AnthropicStreamEvent? evt;
            try
            {
                evt = JsonSerializer.Deserialize<AnthropicStreamEvent>(data, _options);
            }
            catch (JsonException)
            {
                _logger.LogDebug("Anthropic skipped a stream event that is not valid JSON");
                return (false, null);
            }

            if (evt == null) return (false, null);

            ApplyUsage(evt);
            return (false, ApplyContentBlock(evt));
        }

        public IEnumerable<string> ToolCallTokens()
        {
            foreach (var (index, (name, jsonBuilder)) in _toolJsonAccumulators)
            {
                var tcJson = JsonSerializer.Serialize(new
                {
                    toolCall = true,
                    index,
                    name,
                    arguments = jsonBuilder.ToString()
                }, _options);
                yield return $"{LLMStreamingTokens.ToolCallPrefix}{tcJson}";
            }
        }

        private void ApplyUsage(AnthropicStreamEvent evt)
        {
            if (_currentEventType == SseEventMessageStart && evt.Message?.Usage != null)
            {
                Usage = evt.Message.Usage;
            }
            else if (_currentEventType == SseEventMessageDelta && evt.Usage != null && Usage != null)
            {
                Usage.OutputTokens = evt.Usage.OutputTokens;
            }
        }

        private string? ApplyContentBlock(AnthropicStreamEvent evt)
        {
            if (_currentEventType == SseEventContentBlockStart
                && evt.ContentBlock?.Type == ContentBlockTypeToolUse
                && evt.ContentBlock.Name != null)
            {
                _toolJsonAccumulators[evt.Index] = (evt.ContentBlock.Name, new StringBuilder());
                HasToolCalls = true;
            }
            else if (_currentEventType == SseEventContentBlockDelta && evt.Delta != null)
            {
                if (evt.Delta.Type == DeltaTypeTextDelta && evt.Delta.Text != null)
                {
                    return evt.Delta.Text;
                }
                else if (evt.Delta.Type == DeltaTypeInputJsonDelta && evt.Delta.PartialJson != null)
                {
                    if (_toolJsonAccumulators.TryGetValue(evt.Index, out var acc))
                    {
                        acc.Json.Append(evt.Delta.PartialJson);
                        _toolJsonAccumulators[evt.Index] = acc;
                    }
                }
            }

            return null;
        }
    }
}
