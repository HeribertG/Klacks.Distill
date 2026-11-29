// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Api.Infrastructure.Llm;

/// <summary>
/// Talks to a stored provider for the model update through the provider's own client (<see cref="LlmProviderFactory.CreateProvider"/>),
/// so each provider is asked with its own key headers, and only at its stored endpoint (the HTTP client's base address). The HTTP client
/// (<see cref="HttpClientName"/>) follows no redirect, caps a buffered answer at <see cref="MaxListBytes"/> and gives up after
/// <see cref="ListTimeoutSeconds"/>; it does not block private networks, because it calls only the endpoint the owner stored, the one a
/// pass calls too (a local Ollama must work).
/// The list: one GET of "models" below the endpoint; read at most <see cref="MaxListBytes"/>; OpenAI and Anthropic shape
/// (<c>data[].id</c> with <c>name</c> or <c>display_name</c>) and Gemini shape (<c>models[].name</c> without the "models/" prefix, with
/// <c>displayName</c>). A key that cannot be decrypted is <see cref="ModelListOutcome.NoKey"/> and nothing is sent; no answer (refused,
/// timed out) is Unreachable; any other answer than a readable 2xx list is ProviderError.
/// The test call: the fixed prompt "Reply with ok", no system prompt, no history, at most 5 output tokens, temperature 0, at most
/// <see cref="TestTimeout"/> (15 s). It is classified from the status the <see cref="ResponseObservingHandler"/> saw, never from the
/// provider's text: 401 and 403 Unauthorized, 429 RateLimited, another non-2xx status Other, a 2xx answer the client could not read
/// BadAnswer, no answer Unreachable, the time limit Timeout. Only exception types are logged.
/// </summary>
/// <param name="httpClientFactory">Supplies the model update client</param>
/// <param name="providers">Builds the client of a stored provider with its decrypted key</param>
/// <param name="logger">Receives the kind of a failure</param>
public sealed class LlmModelEndpointClient(
    IHttpClientFactory httpClientFactory, LlmProviderFactory providers, ILogger<LlmModelEndpointClient> logger) : ILlmModelEndpointClient
{
    public const string HttpClientName = "llm-sync";
    public const int MaxListBytes = 4 * 1024 * 1024;
    public const int ListTimeoutSeconds = 30;
    public const string TestPrompt = "Reply with ok";
    public const int TestMaxOutputTokens = 5;
    public const int TestTimeoutSeconds = 15;

    private const string ModelsPath = "models";
    private const string DataProperty = "data";
    private const string ModelsProperty = "models";
    private const string IdProperty = "id";
    private const string NameProperty = "name";
    private const string DisplayNameProperty = "display_name";
    private const string GeminiDisplayNameProperty = "displayName";
    private const string GeminiModelPrefix = "models/";
    private const int ReadBufferBytes = 81920;

    internal TimeSpan TestTimeout { get; set; } = TimeSpan.FromSeconds(TestTimeoutSeconds);

    public async Task<ProviderModelList> ListModelsAsync(LlmProviderSetting provider, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(HttpClientName);
        if (providers.CreateProvider(provider, client) is null || client.BaseAddress is null)
        {
            return new ProviderModelList(ModelListOutcome.NoKey, []);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(ListTimeoutSeconds));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(client.BaseAddress, ModelsPath));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("The model list of provider {ProviderId} answered {StatusCode}", provider.ProviderId, (int)response.StatusCode);
                return new ProviderModelList(ModelListOutcome.ProviderError, []);
            }

            var body = await ReadCappedAsync(response, timeout.Token);
            var models = body is null ? null : Parse(body);
            return models is null
                ? new ProviderModelList(ModelListOutcome.ProviderError, [])
                : new ProviderModelList(ModelListOutcome.Listed, models);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning("The model list of provider {ProviderId} could not be read ({ExceptionType})", provider.ProviderId, exception.GetType().Name);
            return new ProviderModelList(ModelListOutcome.Unreachable, []);
        }
    }

    public async Task<ModelProbeResult> TestModelAsync(LlmProviderSetting provider, string apiModelId, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(HttpClientName);
        var llm = providers.CreateProvider(provider, client);
        if (llm is null)
        {
            return new ModelProbeResult(false, ModelTestErrorKind.Unauthorized, 0, 0, 0);
        }

        var observation = new ResponseObservation();
        var stopwatch = Stopwatch.StartNew();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TestTimeout);
        ResponseObservingHandler.Current.Value = observation;
        try
        {
            var response = await llm.ProcessAsync(TestRequest(apiModelId), timeout.Token).WaitAsync(TestTimeout, cancellationToken);
            return Classify(response, observation, stopwatch, timeout.IsCancellationRequested);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The test call of a model of provider {ProviderId} failed ({ExceptionType})", provider.ProviderId, exception.GetType().Name);
            var timedOut = exception is TimeoutException or OperationCanceledException || timeout.IsCancellationRequested;
            return new ModelProbeResult(
                false, timedOut ? ModelTestErrorKind.Timeout : KindWithoutAnswer(observation), Elapsed(stopwatch), 0, 0);
        }
        finally
        {
            ResponseObservingHandler.Current.Value = null;
        }
    }

    private static LLMProviderRequest TestRequest(string apiModelId) => new()
    {
        ModelId = apiModelId,
        Message = TestPrompt,
        MaxTokens = TestMaxOutputTokens,
        Temperature = 0,
    };

    private static ModelProbeResult Classify(
        LLMProviderResponse response, ResponseObservation observation, Stopwatch stopwatch, bool timedOut)
    {
        var inputTokens = response.Usage.InputTokens + response.Usage.CacheCreationInputTokens + response.Usage.CacheReadInputTokens;
        var outputTokens = response.Usage.OutputTokens;
        var kind = observation.StatusCode switch
        {
            _ when timedOut || observation.Cancelled => ModelTestErrorKind.Timeout,
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => ModelTestErrorKind.Unauthorized,
            HttpStatusCode.TooManyRequests => ModelTestErrorKind.RateLimited,
            { } status when (int)status is < 200 or > 299 => ModelTestErrorKind.Other,
            { } => response.Success ? (ModelTestErrorKind?)null : ModelTestErrorKind.BadAnswer,
            null => response.Success ? null : KindWithoutAnswer(observation),
        };
        return new ModelProbeResult(kind is null, kind, Elapsed(stopwatch), inputTokens, outputTokens);
    }

    private static ModelTestErrorKind KindWithoutAnswer(ResponseObservation observation) =>
        observation.Failed ? ModelTestErrorKind.Unreachable : ModelTestErrorKind.Other;

    private static int Elapsed(Stopwatch stopwatch) => (int)Math.Min(int.MaxValue, stopwatch.ElapsedMilliseconds);

    private static async Task<byte[]?> ReadCappedAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadBufferBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxListBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static List<DiscoveredModel>? Parse(byte[] body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (root.TryGetProperty(DataProperty, out var data) && data.ValueKind == JsonValueKind.Array)
            {
                return Entries(data, IdProperty, string.Empty, NameProperty, DisplayNameProperty);
            }

            if (root.TryGetProperty(ModelsProperty, out var models) && models.ValueKind == JsonValueKind.Array)
            {
                return Entries(models, NameProperty, GeminiModelPrefix, GeminiDisplayNameProperty, GeminiDisplayNameProperty);
            }

            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static List<DiscoveredModel> Entries(JsonElement array, string idProperty, string idPrefix, string nameProperty, string otherNameProperty)
    {
        var entries = new List<DiscoveredModel>();
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || Text(item, idProperty) is not { } id)
            {
                continue;
            }

            var apiModelId = idPrefix.Length > 0 && id.StartsWith(idPrefix, StringComparison.OrdinalIgnoreCase) ? id[idPrefix.Length..] : id;
            entries.Add(new DiscoveredModel(apiModelId, Text(item, nameProperty) ?? Text(item, otherNameProperty)));
        }

        return entries;
    }

    private static string? Text(JsonElement item, string property) =>
        item.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
