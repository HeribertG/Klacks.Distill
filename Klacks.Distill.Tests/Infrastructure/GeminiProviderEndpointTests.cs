// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The Google client sends every request only to the stored endpoint: requests with a system prompt or tools go to the stored
/// endpoint with its last "v1/" segment replaced by "v1beta/", never to Google's fixed address; with a stored endpoint that does not end
/// in "v1/" or "v1beta/" every generate and stream request is refused before anything is sent.
/// </summary>
[TestFixture]
public class GeminiProviderEndpointTests
{
    private const string ApiKey = "gemini-endpoint-key-41af";
    private const string ProxyHost = "gemini-proxy.test";
    private const string ProxyBase = "https://gemini-proxy.test/google/v1/";
    private const string GenerateJson =
        """{"candidates":[{"content":{"parts":[{"text":"ok"}]},"finishReason":"STOP"}],"usageMetadata":{"promptTokenCount":3,"candidatesTokenCount":1}}""";

    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());
    private ServiceProvider _services = null!;

    [SetUp]
    public void SetUp()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        _services = services.BuildServiceProvider();
    }

    [TearDown]
    public async Task TearDown() => await _services.DisposeAsync();

    [Test]
    public async Task Every_request_goes_only_to_the_stored_host_also_with_a_system_prompt_or_tools()
    {
        var handler = Answering();
        var provider = ProviderOn(ProxyBase, handler);

        var plain = await provider.ProcessAsync(Request());
        var withSystemPrompt = await provider.ProcessAsync(Request(systemPrompt: true));
        var withTools = await provider.ProcessAsync(Request(tools: true));
        await DrainAsync(provider.ProcessStreamAsync(Request(systemPrompt: true)));
        await DrainAsync(provider.ProcessStreamAsync(Request(tools: true)));
        await DrainAsync(provider.ProcessStreamAsync(Request()));

        (plain.Success, withSystemPrompt.Success, withTools.Success).ShouldBe((true, true, true));
        handler.Requests.Count.ShouldBe(6);
        handler.Requests.ShouldAllBe(request => request.RequestUri!.Host == ProxyHost);
        handler.Requests.Select(request => request.RequestUri!.AbsolutePath).ShouldBe(
        [
            "/google/v1/models/gemini-x:generateContent",
            "/google/v1beta/models/gemini-x:generateContent",
            "/google/v1beta/models/gemini-x:generateContent",
            "/google/v1beta/models/gemini-x:streamGenerateContent",
            "/google/v1beta/models/gemini-x:streamGenerateContent",
            "/google/v1/models/gemini-x:streamGenerateContent",
        ]);
    }

    [Test]
    public async Task A_stored_v1beta_endpoint_is_used_as_it_is()
    {
        var handler = Answering();

        await ProviderOn("https://gemini-proxy.test/v1beta/", handler).ProcessAsync(Request(systemPrompt: true));

        handler.Requests.Single().RequestUri!.ToString().ShouldBe("https://gemini-proxy.test/v1beta/models/gemini-x:generateContent");
    }

    [Test]
    public async Task With_a_stored_endpoint_that_does_not_end_in_v1_or_v1beta_every_request_is_refused_unsent()
    {
        var handler = Answering();
        var provider = ProviderOn("https://gemini-proxy.test/custom/", handler);

        var plain = await provider.ProcessAsync(Request());
        var withSystemPrompt = await provider.ProcessAsync(Request(systemPrompt: true));
        var withTools = await provider.ProcessAsync(Request(tools: true));
        var streamRefusal = await Should.ThrowAsync<InvalidOperationException>(() => DrainAsync(provider.ProcessStreamAsync(Request(systemPrompt: true))));
        await Should.ThrowAsync<InvalidOperationException>(() => DrainAsync(provider.ProcessStreamAsync(Request())));

        (plain.Success, withSystemPrompt.Success, withTools.Success).ShouldBe((false, false, false));
        handler.Requests.ShouldBeEmpty();
        string.Join("\n", plain.Error, withSystemPrompt.Error, withTools.Error, streamRefusal.Message).ShouldNotContain(ApiKey);
    }

    private ILLMProvider ProviderOn(string baseUrl, FuncHttpMessageHandler handler)
    {
        var factory = new LlmProviderFactory(
            _services, Substitute.For<IHttpClientFactory>(), Substitute.For<ILlmSettingsRepository>(), _protector,
            NullLogger<LlmProviderFactory>.Instance);
        var stored = new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = LlmProviderIds.Google, ProviderName = "Google", BaseUrl = baseUrl,
            ProtectedApiKey = _protector.Protect(ApiKey), RequiresApiKey = true, IsEnabled = true, Priority = 1,
        };
        return factory.CreateProvider(stored, new HttpClient(handler, disposeHandler: false)).ShouldNotBeNull();
    }

    private static LLMProviderRequest Request(bool systemPrompt = false, bool tools = false) => new()
    {
        ModelId = "gemini-x",
        Message = "hello",
        SystemPrompt = systemPrompt ? "You are a test." : string.Empty,
        AvailableFunctions = tools ? [new LLMFunction { Name = "lookup", Description = "Looks up." }] : [],
        MaxTokens = 5,
    };

    private static async Task DrainAsync(IAsyncEnumerable<string> stream)
    {
        await foreach (var _ in stream)
        {
        }
    }

    private static FuncHttpMessageHandler Answering() => new((request, _) =>
    {
        var streaming = request.RequestUri!.AbsolutePath.Contains("streamGenerateContent", StringComparison.Ordinal);
        var body = streaming ? $"data: {GenerateJson}\n\n" : GenerateJson;
        var mediaType = streaming ? MediaTypeNames.Text.EventStream : MediaTypeNames.Application.Json;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, mediaType) });
    });
}
