// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Anthropic;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.DeepSeek;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Gemini;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Generic;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Mistral;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.OpenAI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class ProviderLogLeakTests
{
    private const string Marker = "LEAKMARKER-7f3a9c";
    private const string BaseUrl = "http://llm.test/v1/";
    private const string ApiKey = "test-key";
    private const string AnthropicApiVersion = "2023-06-01";
    private const string ModelId = "test-model";
    private const string ErrorBody =
        """{"error":{"message":"rejected LEAKMARKER-7f3a9c","type":"invalid_request_error"},"echo":"LEAKMARKER-7f3a9c"}""";
    private const string NonChatErrorBody =
        """{"error":{"message":"this is not a chat model LEAKMARKER-7f3a9c"},"echo":"LEAKMARKER-7f3a9c"}""";
    private const string OpenAiSuccessBody =
        """{"choices":[{"index":0,"message":{"role":"assistant","content":"answer LEAKMARKER-7f3a9c"},"finish_reason":"stop"}],"usage":{"prompt_tokens":3,"completion_tokens":1,"total_tokens":4}}""";
    private const string AnthropicSuccessBody =
        """{"id":"msg_1","type":"message","role":"assistant","content":[{"type":"text","text":"answer LEAKMARKER-7f3a9c"}],"usage":{"input_tokens":3,"output_tokens":1}}""";
    private const string GeminiSuccessBody =
        """{"candidates":[{"content":{"role":"model","parts":[{"text":"answer LEAKMARKER-7f3a9c"}]},"finishReason":"STOP"}],"usageMetadata":{"promptTokenCount":3,"candidatesTokenCount":1}}""";

    private static IEnumerable<TestCaseData> Providers()
    {
        yield return new TestCaseData(typeof(GenericOpenAICompatibleProvider), "ollama", OpenAiSuccessBody).SetArgDisplayNames("Generic");
        yield return new TestCaseData(typeof(OpenAIProvider), "openai", OpenAiSuccessBody).SetArgDisplayNames("OpenAI");
        yield return new TestCaseData(typeof(DeepSeekProvider), "deepseek", OpenAiSuccessBody).SetArgDisplayNames("DeepSeek");
        yield return new TestCaseData(typeof(AnthropicProvider), "anthropic", AnthropicSuccessBody).SetArgDisplayNames("Anthropic");
        yield return new TestCaseData(typeof(GeminiProvider), "google", GeminiSuccessBody).SetArgDisplayNames("Gemini");
        yield return new TestCaseData(typeof(MistralProvider), "mistral", OpenAiSuccessBody).SetArgDisplayNames("Mistral");
    }

    [TestCaseSource(nameof(Providers))]
    public async Task A_rejected_request_logs_neither_the_body_nor_the_provider_message_for_422(
        Type providerType, string providerId, string successBody)
    {
        await AssertRejectedRequestLeavesNoTraceAsync(providerType, providerId, HttpStatusCode.UnprocessableEntity, ErrorBody);
    }

    [TestCaseSource(nameof(Providers))]
    public async Task A_rejected_request_logs_neither_the_body_nor_the_provider_message_for_500(
        Type providerType, string providerId, string successBody)
    {
        await AssertRejectedRequestLeavesNoTraceAsync(providerType, providerId, HttpStatusCode.InternalServerError, ErrorBody);
    }

    [TestCaseSource(nameof(Providers))]
    public async Task A_non_chat_model_rejection_logs_neither_the_body_nor_the_provider_message(
        Type providerType, string providerId, string successBody)
    {
        await AssertRejectedRequestLeavesNoTraceAsync(providerType, providerId, HttpStatusCode.BadRequest, NonChatErrorBody);
    }

    [TestCaseSource(nameof(Providers))]
    public async Task A_successful_response_logs_none_of_its_content(
        Type providerType, string providerId, string successBody)
    {
        var (provider, capture) = Build(providerType, providerId, HttpStatusCode.OK, successBody);

        var response = await provider.ProcessAsync(new LLMProviderRequest { Message = "hi", ModelId = ModelId });

        response.Success.ShouldBeTrue();
        response.Content.ShouldContain(Marker);
        AssertNoMarker(capture);
    }

    [TestCaseSource(nameof(Providers))]
    public async Task A_rejected_stream_logs_neither_the_body_nor_the_provider_message_for_422(
        Type providerType, string providerId, string successBody)
    {
        await AssertRejectedStreamLeavesNoTraceAsync(providerType, providerId, HttpStatusCode.UnprocessableEntity);
    }

    [TestCaseSource(nameof(Providers))]
    public async Task A_rejected_stream_logs_neither_the_body_nor_the_provider_message_for_500(
        Type providerType, string providerId, string successBody)
    {
        await AssertRejectedStreamLeavesNoTraceAsync(providerType, providerId, HttpStatusCode.InternalServerError);
    }

    [TestCaseSource(nameof(Providers))]
    public async Task A_rejected_model_probe_logs_neither_the_body_nor_the_provider_message(
        Type providerType, string providerId, string successBody)
    {
        var (provider, capture) = Build(providerType, providerId, HttpStatusCode.BadRequest, ErrorBody);

        var result = await provider.TestModelAsync(ModelId);

        result.Passed.ShouldBeFalse();
        capture.Messages.ShouldNotBeEmpty();
        AssertNoMarker(capture);
    }

    private static async Task AssertRejectedRequestLeavesNoTraceAsync(
        Type providerType, string providerId, HttpStatusCode status, string body)
    {
        var (provider, capture) = Build(providerType, providerId, status, body);

        var response = await provider.ProcessAsync(new LLMProviderRequest { Message = "hi", ModelId = ModelId });

        response.Success.ShouldBeFalse();
        response.Error.ShouldNotBeNull().ShouldContain(Marker);
        capture.Messages.ShouldNotBeEmpty();
        AssertNoMarker(capture);
    }

    private static async Task AssertRejectedStreamLeavesNoTraceAsync(Type providerType, string providerId, HttpStatusCode status)
    {
        var (provider, capture) = Build(providerType, providerId, status, ErrorBody);

        try
        {
            await foreach (var _ in provider.ProcessStreamAsync(new LLMProviderRequest { Message = "hi", ModelId = ModelId }))
            {
            }
        }
        catch (InvalidOperationException)
        {
        }

        capture.Messages.ShouldNotBeEmpty();
        AssertNoMarker(capture);
    }

    private static void AssertNoMarker(LogCapture capture)
    {
        capture.AllText.Where(text => text.Contains(Marker, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    private static (ILLMProvider Provider, LogCapture Capture) Build(
        Type providerType, string providerId, HttpStatusCode status, string body)
    {
        var services = new ServiceCollection();
        services.AddSingleton<LogCapture>();
        services.AddSingleton(typeof(ILogger<>), typeof(CapturingLogger<>));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        var serviceProvider = services.BuildServiceProvider();

        var httpClient = new HttpClient(new StubHttpMessageHandler(body, status));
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
        return (provider, serviceProvider.GetRequiredService<LogCapture>());
    }
}
