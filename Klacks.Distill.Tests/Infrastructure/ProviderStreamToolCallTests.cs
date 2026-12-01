// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Anthropic;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.DeepSeek;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Gemini;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Generic;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Mistral;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.OpenAI;
using Klacks.Distill.Tests.Architecture;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Contract of the streaming tool-call protocol for every provider class: canned server-sent-event bodies, delivered in small byte
/// chunks, must reach the caller as content tokens, tool-call prefix payloads (name, index, argument fragments) and the end token.
/// </summary>
[TestFixture]
public class ProviderStreamToolCallTests
{
    private const string BaseUrl = "http://llm.test/v1/";
    private const string ApiKey = "test-key";
    private const string AnthropicApiVersion = "2023-06-01";
    private const string ModelId = "test-model";
    private const string ProvidersFolder = "Infrastructure/Services/Assistant/Providers";
    private const string FirstFunction = "list_notes";
    private const string SecondFunction = "get_note";
    private const string FirstArguments = """{"state":"open","take":5}""";
    private const string SecondArguments = """{"id":"abc"}""";
    private const string FirstContent = "Looking";
    private const string SecondContent = " up notes";
    private const int ChunkSizeBytes = 7;
    private const byte NulByte = 0;
    private const string DoneLine = "data: [DONE]";

    private const string OpenAiTools = "OpenAiTools";
    private const string OpenAiLegacy = "OpenAiLegacy";
    private const string AnthropicFamily = "Anthropic";
    private const string GeminiFamily = "Gemini";

    private sealed record ToolCallPayload(int Index, string? Name, string? Arguments);

    private static IEnumerable<TestCaseData> Providers()
    {
        yield return new TestCaseData(typeof(GenericOpenAICompatibleProvider), "ollama", OpenAiTools).SetArgDisplayNames("Generic");
        yield return new TestCaseData(typeof(OpenAIProvider), "openai", OpenAiLegacy).SetArgDisplayNames("OpenAI");
        yield return new TestCaseData(typeof(DeepSeekProvider), "deepseek", OpenAiTools).SetArgDisplayNames("DeepSeek");
        yield return new TestCaseData(typeof(AnthropicProvider), "anthropic", AnthropicFamily).SetArgDisplayNames("Anthropic");
        yield return new TestCaseData(typeof(GeminiProvider), "google", GeminiFamily).SetArgDisplayNames("Gemini");
        yield return new TestCaseData(typeof(MistralProvider), "mistral", OpenAiTools).SetArgDisplayNames("Mistral");
    }

    private static IEnumerable<TestCaseData> ProvidersWithSeveralCallsPerRound() =>
        Providers().Where(testCase => (string)testCase.Arguments[2]! != OpenAiLegacy);

    [TestCaseSource(nameof(Providers))]
    public async Task A_streamed_tool_call_reaches_the_caller_as_prefix_payload_and_end(Type providerType, string providerId, string family)
    {
        var tokens = await ReadTokensAsync(providerType, providerId, ToolCallBody(family));

        var content = tokens.Where(token => !IsProtocolToken(token)).ToList();
        content.ShouldBe([FirstContent, SecondContent]);

        var calls = Reduce(tokens);
        calls.Count.ShouldBe(1);
        calls[0].Name.ShouldBe(FirstFunction);
        JsonSerializer.Deserialize<JsonElement>(calls[0].Arguments!).GetRawText().ShouldBe(FirstArguments);

        tokens.Count(token => token == LLMStreamingTokens.ToolCallEnd).ShouldBe(1);
        tokens[^1].ShouldBe(LLMStreamingTokens.ToolCallEnd);
        tokens.FindLastIndex(token => token.StartsWith(LLMStreamingTokens.ToolCallPrefix, StringComparison.Ordinal))
            .ShouldBeLessThan(tokens.Count - 1);
    }

    [TestCaseSource(nameof(ProvidersWithSeveralCallsPerRound))]
    public async Task Two_streamed_tool_calls_stay_apart_by_index(Type providerType, string providerId, string family)
    {
        var tokens = await ReadTokensAsync(providerType, providerId, TwoToolCallsBody(family));

        var calls = Reduce(tokens);
        calls.Count.ShouldBe(2);
        calls[0].Name.ShouldBe(FirstFunction);
        calls[1].Name.ShouldBe(SecondFunction);
        JsonSerializer.Deserialize<JsonElement>(calls[1].Arguments!).GetRawText().ShouldBe(SecondArguments);
        tokens.Count(token => token == LLMStreamingTokens.ToolCallEnd).ShouldBe(1);
    }

    [TestCaseSource(nameof(Providers))]
    public async Task Plain_content_streams_unchanged(Type providerType, string providerId, string family)
    {
        var tokens = await ReadTokensAsync(providerType, providerId, PlainBody(family));

        tokens.ShouldBe([FirstContent, SecondContent]);
    }

    [Test]
    public void The_source_contains_no_raw_nul_character()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .Where(path => path.Replace('\\', '/').Contains(ProvidersFolder, StringComparison.Ordinal))
            .Where(path => File.ReadAllBytes(path).Contains(NulByte))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    private static bool IsProtocolToken(string token) =>
        token.StartsWith(LLMStreamingTokens.ToolCallPrefix, StringComparison.Ordinal) || token == LLMStreamingTokens.ToolCallEnd;

    private static List<ToolCallPayload> Reduce(List<string> tokens)
    {
        var order = new List<int>();
        var names = new Dictionary<int, string>();
        var arguments = new Dictionary<int, string>();

        foreach (var token in tokens.Where(token => token.StartsWith(LLMStreamingTokens.ToolCallPrefix, StringComparison.Ordinal)))
        {
            var payload = JsonSerializer.Deserialize<JsonElement>(token[LLMStreamingTokens.ToolCallPrefix.Length..]);
            payload.GetProperty("toolCall").GetBoolean().ShouldBeTrue();
            var index = payload.GetProperty("index").GetInt32();
            if (!order.Contains(index))
            {
                order.Add(index);
                names[index] = string.Empty;
                arguments[index] = string.Empty;
            }

            if (payload.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String && name.GetString()!.Length > 0)
            {
                names[index] = name.GetString()!;
            }

            if (payload.TryGetProperty("arguments", out var fragment) && fragment.ValueKind == JsonValueKind.String)
            {
                arguments[index] += fragment.GetString();
            }
        }

        return order.Select(index => new ToolCallPayload(index, names[index], arguments[index])).ToList();
    }

    private static async Task<List<string>> ReadTokensAsync(Type providerType, string providerId, string body)
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(CapturingLogger<>));
        services.AddSingleton<LogCapture>();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        var serviceProvider = services.BuildServiceProvider();

        var httpClient = new HttpClient(new ChunkedSseHttpMessageHandler(body, ChunkSizeBytes));
        var provider = (ILLMProvider)ActivatorUtilities.CreateInstance(serviceProvider, providerType, httpClient);
        provider.Configure(new LLMProvider
        {
            ProviderId = providerId,
            ProviderName = providerId,
            ApiKey = ApiKey,
            BaseUrl = BaseUrl,
            ApiVersion = AnthropicApiVersion,
            IsEnabled = true,
            RequiresApiKey = true,
        });

        provider.SupportsStreaming.ShouldBeTrue();

        var request = new LLMProviderRequest
        {
            Message = "hi",
            ModelId = ModelId,
            AvailableFunctions =
            [
                new LLMFunction { Name = FirstFunction, Description = "List notes" },
                new LLMFunction { Name = SecondFunction, Description = "Get one note" },
            ],
        };

        var tokens = new List<string>();
        await foreach (var token in provider.ProcessStreamAsync(request))
        {
            tokens.Add(token);
        }

        return tokens;
    }

    private static string PlainBody(string family) => family switch
    {
        OpenAiTools or OpenAiLegacy => Sse(
            OpenAiChunk(new { role = "assistant", content = FirstContent }),
            OpenAiChunk(new { content = SecondContent }),
            OpenAiChunk(new { }, "stop"),
            DoneLine),
        AnthropicFamily => AnthropicBody([]),
        GeminiFamily => GeminiBody([]),
        _ => throw new ArgumentOutOfRangeException(nameof(family)),
    };

    private static string ToolCallBody(string family) => family switch
    {
        OpenAiTools => Sse(
            OpenAiChunk(new { role = "assistant", content = FirstContent }),
            OpenAiChunk(new { content = SecondContent }),
            OpenAiChunk(ToolDelta(0, FirstFunction, string.Empty, "call_1")),
            OpenAiChunk(ToolDelta(0, null, "{\"state\":", null)),
            OpenAiChunk(ToolDelta(0, null, "\"open\",\"take\":5}", null)),
            OpenAiChunk(new { }, "tool_calls"),
            DoneLine),
        OpenAiLegacy => Sse(
            OpenAiChunk(new { role = "assistant", content = FirstContent }),
            OpenAiChunk(new { content = SecondContent }),
            OpenAiChunk(new { function_call = new { name = FirstFunction, arguments = string.Empty } }),
            OpenAiChunk(new { function_call = new { arguments = "{\"state\":" } }),
            OpenAiChunk(new { function_call = new { arguments = "\"open\",\"take\":5}" } }),
            OpenAiChunk(new { }, "function_call"),
            DoneLine),
        AnthropicFamily => AnthropicBody([(FirstFunction, ["{\"state\":", "\"open\",\"take\":5}"])]),
        GeminiFamily => GeminiBody([(FirstFunction, FirstArguments)]),
        _ => throw new ArgumentOutOfRangeException(nameof(family)),
    };

    private static string TwoToolCallsBody(string family) => family switch
    {
        OpenAiTools => Sse(
            OpenAiChunk(ToolDelta(0, FirstFunction, string.Empty, "call_1")),
            OpenAiChunk(ToolDelta(0, null, "{\"state\":\"open\",", null)),
            OpenAiChunk(ToolDelta(1, SecondFunction, string.Empty, "call_2")),
            OpenAiChunk(ToolDelta(0, null, "\"take\":5}", null)),
            OpenAiChunk(ToolDelta(1, null, SecondArguments, null)),
            OpenAiChunk(new { }, "tool_calls"),
            DoneLine),
        AnthropicFamily => AnthropicBody(
        [
            (FirstFunction, ["{\"state\":", "\"open\",\"take\":5}"]),
            (SecondFunction, ["{\"id\":", "\"abc\"}"]),
        ]),
        GeminiFamily => GeminiBody([(FirstFunction, FirstArguments), (SecondFunction, SecondArguments)]),
        _ => throw new ArgumentOutOfRangeException(nameof(family)),
    };

    private static object ToolDelta(int index, string? name, string arguments, string? id) => new
    {
        tool_calls = new[]
        {
            new
            {
                index,
                id,
                type = id is null ? null : "function",
                function = new { name, arguments },
            },
        },
    };

    private static string AnthropicBody(IReadOnlyList<(string Name, string[] Fragments)> toolCalls)
    {
        var lines = new List<string>
        {
            AnthropicEvent("message_start", new { type = "message_start", message = new { usage = new { input_tokens = 11, output_tokens = 1 } } }),
            AnthropicEvent("content_block_start", new { type = "content_block_start", index = 0, content_block = new { type = "text", text = string.Empty } }),
            AnthropicEvent("content_block_delta", new { type = "content_block_delta", index = 0, delta = new { type = "text_delta", text = FirstContent } }),
            AnthropicEvent("content_block_delta", new { type = "content_block_delta", index = 0, delta = new { type = "text_delta", text = SecondContent } }),
            AnthropicEvent("content_block_stop", new { type = "content_block_stop", index = 0 }),
        };

        for (var call = 0; call < toolCalls.Count; call++)
        {
            var blockIndex = call + 1;
            lines.Add(AnthropicEvent("content_block_start", new
            {
                type = "content_block_start",
                index = blockIndex,
                content_block = new { type = "tool_use", id = $"toolu_{blockIndex}", name = toolCalls[call].Name },
            }));
            foreach (var fragment in toolCalls[call].Fragments)
            {
                lines.Add(AnthropicEvent("content_block_delta", new
                {
                    type = "content_block_delta",
                    index = blockIndex,
                    delta = new { type = "input_json_delta", partial_json = fragment },
                }));
            }

            lines.Add(AnthropicEvent("content_block_stop", new { type = "content_block_stop", index = blockIndex }));
        }

        var stopReason = toolCalls.Count > 0 ? "tool_use" : "end_turn";
        lines.Add(AnthropicEvent("message_delta", new { type = "message_delta", delta = new { stop_reason = stopReason }, usage = new { output_tokens = 20 } }));
        lines.Add(AnthropicEvent("message_stop", new { type = "message_stop" }));
        return string.Concat(lines);
    }

    private static string GeminiBody(IReadOnlyList<(string Name, string Arguments)> toolCalls)
    {
        var frames = new List<string>
        {
            GeminiFrame([new { text = FirstContent }]),
            GeminiFrame([new { text = SecondContent }]),
        };

        if (toolCalls.Count > 0)
        {
            var parts = toolCalls
                .Select(call => (object)new { functionCall = new { name = call.Name, args = JsonSerializer.Deserialize<JsonElement>(call.Arguments) } })
                .ToArray();
            frames.Add(GeminiFrame(parts, "STOP"));
        }

        return Sse(frames.ToArray());
    }

    private static string GeminiFrame(object[] parts, string? finishReason = null) =>
        DataLine(new { candidates = new[] { new { content = new { role = "model", parts }, finishReason } } });

    private static string OpenAiChunk(object delta, string? finishReason = null) =>
        DataLine(new { choices = new[] { new { index = 0, delta, finish_reason = finishReason } } });

    private static string AnthropicEvent(string eventName, object data) => $"event: {eventName}\n{DataLine(data)}\n\n";

    private static string DataLine(object data) => $"data: {JsonSerializer.Serialize(data)}";

    private static string Sse(params string[] dataLines) => string.Concat(dataLines.Select(line => line + "\n\n"));
}
