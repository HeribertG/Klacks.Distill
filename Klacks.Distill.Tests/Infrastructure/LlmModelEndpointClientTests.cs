// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class LlmModelEndpointClientTests
{
    private const string ApiKey = "sync-endpoint-key-5d2e";
    private const string BaseUrl = "https://llm.test/v1/";
    private const string CompletionJson =
        """{"choices":[{"index":0,"message":{"role":"assistant","content":"ok"},"finish_reason":"stop"}],"usage":{"prompt_tokens":11,"completion_tokens":1,"total_tokens":12}}""";

    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());
    private LogCapture _log = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public void SetUp()
    {
        _log = new LogCapture();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(new CapturingLoggerProvider(_log)));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        _services = services.BuildServiceProvider();
    }

    [TearDown]
    public async Task TearDown() => await _services.DisposeAsync();

    [Test]
    public async Task An_openai_shaped_list_is_read_with_the_key_only_from_the_providers_endpoint()
    {
        var handler = Answering(HttpStatusCode.OK, """{"data":[{"id":"gpt-4o"},{"id":"meta/llama-3","name":"Llama 3"}]}""");

        var list = await ClientWith(handler).ListModelsAsync(Provider("groq"), CancellationToken.None);

        list.Outcome.ShouldBe(ModelListOutcome.Listed);
        list.Models.ShouldBe([new DiscoveredModel("gpt-4o", null), new DiscoveredModel("meta/llama-3", "Llama 3")]);
        var request = handler.Requests.Single();
        (request.Method, request.RequestUri).ShouldBe((HttpMethod.Get, new Uri(BaseUrl + "models")));
        request.Headers.Authorization!.Parameter.ShouldBe(ApiKey);
    }

    [Test]
    public async Task An_anthropic_and_a_gemini_shaped_list_are_read()
    {
        var anthropic = Answering(HttpStatusCode.OK, """{"data":[{"id":"claude-x","display_name":"Claude X"}]}""");
        var gemini = Answering(HttpStatusCode.OK, """{"models":[{"name":"models/gemini-2.5-flash","displayName":"Gemini 2.5 Flash"}]}""");

        var fromAnthropic = await ClientWith(anthropic).ListModelsAsync(Provider(LlmProviderIds.Anthropic, apiVersion: "2023-06-01"), CancellationToken.None);
        var fromGemini = await ClientWith(gemini).ListModelsAsync(Provider(LlmProviderIds.Google), CancellationToken.None);

        fromAnthropic.Models.ShouldBe([new DiscoveredModel("claude-x", "Claude X")]);
        anthropic.Requests.Single().Headers.GetValues("x-api-key").ShouldBe([ApiKey]);
        fromGemini.Models.ShouldBe([new DiscoveredModel("gemini-2.5-flash", "Gemini 2.5 Flash")]);
        gemini.Requests.Single().Headers.GetValues("x-goog-api-key").ShouldBe([ApiKey]);
    }

    [Test]
    public async Task Anthropic_and_gemini_are_asked_for_the_largest_page_and_other_providers_without_a_query()
    {
        var anthropic = Answering(HttpStatusCode.OK, """{"data":[]}""");
        var gemini = Answering(HttpStatusCode.OK, """{"models":[]}""");
        var other = Answering(HttpStatusCode.OK, """{"data":[]}""");

        await ClientWith(anthropic).ListModelsAsync(Provider(LlmProviderIds.Anthropic, apiVersion: "2023-06-01"), CancellationToken.None);
        await ClientWith(gemini).ListModelsAsync(Provider(LlmProviderIds.Google), CancellationToken.None);
        await ClientWith(other).ListModelsAsync(Provider("groq"), CancellationToken.None);

        anthropic.Requests.Single().RequestUri.ShouldBe(new Uri(BaseUrl + "models?limit=1000"));
        gemini.Requests.Single().RequestUri.ShouldBe(new Uri(BaseUrl + "models?pageSize=1000"));
        other.Requests.Single().RequestUri.ShouldBe(new Uri(BaseUrl + "models"));
    }

    [TestCase("""{"data":[{"id":"a"}],"has_more":true}""", true)]
    [TestCase("""{"data":[{"id":"a"}],"has_more":false}""", false)]
    [TestCase("""{"models":[{"name":"models/a"}],"nextPageToken":"page-2"}""", true)]
    [TestCase("""{"models":[{"name":"models/a"}],"nextPageToken":""}""", false)]
    [TestCase("""{"data":[{"id":"a"}],"next_page_token":"page-2"}""", true)]
    [TestCase("""{"data":[{"id":"a"}]}""", false)]
    public async Task A_list_that_signals_more_pages_is_marked_incomplete(string body, bool incomplete)
    {
        var list = await ClientWith(Answering(HttpStatusCode.OK, body)).ListModelsAsync(Provider("groq"), CancellationToken.None);

        (list.Outcome, list.Models.Count, list.Incomplete).ShouldBe((ModelListOutcome.Listed, 1, incomplete));
    }

    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.Found)]
    public async Task A_list_answer_that_is_not_a_success_is_a_provider_error(HttpStatusCode status)
    {
        var list = await ClientWith(Answering(status, """{"error":{"message":"secret provider text"}}""")).ListModelsAsync(Provider("groq"), CancellationToken.None);

        (list.Outcome, list.Models.Count).ShouldBe((ModelListOutcome.ProviderError, 0));
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    public async Task A_list_answer_that_refuses_the_key_is_a_rejected_key(HttpStatusCode status)
    {
        var list = await ClientWith(Answering(status, """{"error":{"message":"secret provider text"}}""")).ListModelsAsync(Provider("groq"), CancellationToken.None);

        (list.Outcome, list.Models.Count).ShouldBe((ModelListOutcome.KeyRejected, 0));
    }

    [TestCase("not json")]
    [TestCase("""{"object":"list"}""")]
    [TestCase("""{"data":"x"}""")]
    public async Task A_list_that_cannot_be_read_is_a_provider_error(string body)
    {
        var list = await ClientWith(Answering(HttpStatusCode.OK, body)).ListModelsAsync(Provider("groq"), CancellationToken.None);

        list.Outcome.ShouldBe(ModelListOutcome.ProviderError);
    }

    [Test]
    public async Task A_list_bigger_than_the_cap_is_a_provider_error()
    {
        var huge = "{\"data\":[" + string.Join(",", Enumerable.Repeat("{\"id\":\"" + new string('m', 90) + "\"}", 50_000)) + "]}";

        var list = await ClientWith(Answering(HttpStatusCode.OK, huge)).ListModelsAsync(Provider("groq"), CancellationToken.None);

        Encoding.UTF8.GetByteCount(huge).ShouldBeGreaterThan(LlmModelEndpointClient.MaxListBytes);
        list.Outcome.ShouldBe(ModelListOutcome.ProviderError);
    }

    [Test]
    public async Task A_list_request_and_a_test_call_the_connect_guard_refused_name_the_missing_approval()
    {
        var blocked = new FuncHttpMessageHandler((_, _) =>
            throw new HttpRequestException("refused", new PrivateNetworkAccessBlockedException("llm.test")));

        var list = await ClientWith(blocked).ListModelsAsync(Provider("groq"), CancellationToken.None);
        var test = await ClientWith(blocked).TestModelAsync(Provider("groq"), "m", CancellationToken.None);

        (list.Outcome, list.Models.Count).ShouldBe((ModelListOutcome.DestinationNotApproved, 0));
        (test.Passed, test.ErrorKind).ShouldBe((false, (ModelTestErrorKind?)ModelTestErrorKind.DestinationNotApproved));
    }

    [Test]
    public async Task A_list_request_that_gets_no_answer_is_unreachable()
    {
        var handler = new FuncHttpMessageHandler((_, _) => throw new HttpRequestException("connection refused"));

        var list = await ClientWith(handler).ListModelsAsync(Provider("groq"), CancellationToken.None);

        list.Outcome.ShouldBe(ModelListOutcome.Unreachable);
    }

    [Test]
    public async Task A_stored_key_that_cannot_be_decrypted_is_no_key_and_nothing_is_sent()
    {
        var handler = Answering(HttpStatusCode.OK, "{}");
        var provider = Provider("groq");
        provider.ProtectedApiKey = "not-a-protected-payload";

        var list = await ClientWith(handler).ListModelsAsync(provider, CancellationToken.None);

        list.Outcome.ShouldBe(ModelListOutcome.NoKey);
        handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_test_call_sends_only_the_fixed_prompt_with_five_output_tokens_and_reports_the_tokens()
    {
        string? body = null;
        var handler = new FuncHttpMessageHandler(async (request, token) =>
        {
            body = await request.Content!.ReadAsStringAsync(token);
            return Json(HttpStatusCode.OK, CompletionJson);
        });

        var result = await ClientWith(handler).TestModelAsync(Provider("groq"), "llama-3", CancellationToken.None);

        (result.Passed, result.ErrorKind, result.InputTokens, result.OutputTokens).ShouldBe((true, (ModelTestErrorKind?)null, 11, 1));
        var request = handler.Requests.Single();
        request.RequestUri!.ToString().ShouldStartWith(BaseUrl);
        request.Headers.Authorization!.Parameter.ShouldBe(ApiKey);
        var json = JsonDocument.Parse(body!).RootElement;
        json.GetProperty("model").GetString().ShouldBe("llama-3");
        json.GetProperty("max_tokens").GetInt32().ShouldBe(5);
        var messages = json.GetProperty("messages").EnumerateArray().ToList();
        messages.Count.ShouldBe(1);
        messages[0].GetProperty("content").GetString().ShouldBe("Reply with ok");
    }

    [TestCase(HttpStatusCode.Unauthorized, ModelTestErrorKind.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden, ModelTestErrorKind.Unauthorized)]
    [TestCase(HttpStatusCode.TooManyRequests, ModelTestErrorKind.RateLimited)]
    [TestCase(HttpStatusCode.BadRequest, ModelTestErrorKind.Other)]
    [TestCase(HttpStatusCode.InternalServerError, ModelTestErrorKind.Other)]
    public async Task A_refused_test_call_gets_the_kind_of_its_status_and_no_provider_text(HttpStatusCode status, ModelTestErrorKind kind)
    {
        var handler = Answering(status, """{"error":{"message":"provider secret text sk-123"}}""");

        var result = await ClientWith(handler).TestModelAsync(Provider("groq"), "llama-3", CancellationToken.None);

        (result.Passed, result.ErrorKind).ShouldBe((false, (ModelTestErrorKind?)kind));
        string.Join("\n", _log.Messages.Concat(_log.Exceptions)).ShouldNotContain(ApiKey);
    }

    [Test]
    public async Task A_negative_token_count_of_a_test_call_counts_as_zero()
    {
        var answer = """{"choices":[{"index":0,"message":{"role":"assistant","content":"ok"},"finish_reason":"stop"}],"usage":{"prompt_tokens":-100,"completion_tokens":1,"total_tokens":-99}}""";

        var result = await ClientWith(Answering(HttpStatusCode.OK, answer)).TestModelAsync(Provider("groq"), "m", CancellationToken.None);

        (result.Passed, result.InputTokens, result.OutputTokens).ShouldBe((true, 0, 1));
    }

    [Test]
    public async Task The_thinking_tokens_of_a_gemini_test_call_count_as_output()
    {
        var answer = """{"candidates":[{"content":{"parts":[{"text":"ok"}]},"finishReason":"STOP"}],"usageMetadata":{"promptTokenCount":4,"candidatesTokenCount":1,"thoughtsTokenCount":7}}""";

        var result = await ClientWith(Answering(HttpStatusCode.OK, answer)).TestModelAsync(Provider(LlmProviderIds.Google), "gemini-x", CancellationToken.None);

        (result.Passed, result.InputTokens, result.OutputTokens).ShouldBe((true, 4, 8));
    }

    [Test]
    public async Task A_sent_test_call_that_times_out_or_cannot_be_read_counts_a_conservative_estimate_and_a_refused_one_counts_nothing()
    {
        var hanging = new FuncHttpMessageHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Json(HttpStatusCode.OK, CompletionJson);
        });
        var client = (LlmModelEndpointClient)ClientWith(hanging);
        client.TestTimeout = TimeSpan.FromMilliseconds(300);

        var timedOut = await client.TestModelAsync(Provider("groq"), "m", CancellationToken.None);
        var unreadable = await ClientWith(Answering(HttpStatusCode.OK, "{\"choices\":[]}")).TestModelAsync(Provider("groq"), "m", CancellationToken.None);
        var refused = await ClientWith(Answering(HttpStatusCode.Unauthorized, "{}")).TestModelAsync(Provider("groq"), "m", CancellationToken.None);
        var unreachable = await ClientWith(new FuncHttpMessageHandler((_, _) => throw new HttpRequestException("refused")))
            .TestModelAsync(Provider("groq"), "m", CancellationToken.None);

        var estimate = (LlmModelEndpointClient.TestPrompt.Length, LlmModelEndpointClient.TestMaxOutputTokens);
        (timedOut.InputTokens, timedOut.OutputTokens).ShouldBe(estimate);
        (unreadable.InputTokens, unreadable.OutputTokens).ShouldBe(estimate);
        (refused.InputTokens, refused.OutputTokens).ShouldBe((0, 0));
        (unreachable.InputTokens, unreachable.OutputTokens).ShouldBe((0, 0));
    }

    [Test]
    public async Task A_success_answer_that_cannot_be_read_is_a_bad_answer()
    {
        var result = await ClientWith(Answering(HttpStatusCode.OK, "{\"choices\":[]}")).TestModelAsync(Provider("groq"), "m", CancellationToken.None);

        (result.Passed, result.ErrorKind).ShouldBe((false, (ModelTestErrorKind?)ModelTestErrorKind.BadAnswer));
    }

    [Test]
    public async Task A_test_call_that_gets_no_answer_is_unreachable_and_one_that_hangs_is_a_timeout()
    {
        var refused = new FuncHttpMessageHandler((_, _) => throw new HttpRequestException("connection refused"));
        var hanging = new FuncHttpMessageHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Json(HttpStatusCode.OK, CompletionJson);
        });

        var unreachable = await ClientWith(refused).TestModelAsync(Provider("groq"), "m", CancellationToken.None);
        var client = (LlmModelEndpointClient)ClientWith(hanging);
        client.TestTimeout = TimeSpan.FromMilliseconds(300);
        var timedOut = await client.TestModelAsync(Provider("groq"), "m", CancellationToken.None);

        unreachable.ErrorKind.ShouldBe(ModelTestErrorKind.Unreachable);
        timedOut.ErrorKind.ShouldBe(ModelTestErrorKind.Timeout);
    }

    [Test]
    public void The_real_sync_client_follows_no_redirect_caps_the_answer_and_is_bounded_in_time()
    {
        using var services = new ServiceCollection().AddLlmSyncHttpClient().BuildServiceProvider();

        var handler = services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(LlmModelEndpointClient.HttpClientName);
        using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(LlmModelEndpointClient.HttpClientName);

        Primary(handler).AllowAutoRedirect.ShouldBeFalse();
        client.MaxResponseContentBufferSize.ShouldBe(LlmModelEndpointClient.MaxListBytes);
        client.Timeout.ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(LlmModelEndpointClient.ListTimeoutSeconds));
    }

    private static SocketsHttpHandler Primary(HttpMessageHandler handler)
    {
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        return (SocketsHttpHandler)handler;
    }

    private ILlmModelEndpointClient ClientWith(HttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(LlmModelEndpointClient.HttpClientName)
            .Returns(_ => new HttpClient(new ResponseObservingHandler { InnerHandler = handler }, disposeHandler: false));
        var providers = new LlmProviderFactory(
            _services, Substitute.For<IHttpClientFactory>(), Substitute.For<ILlmSettingsRepository>(), _protector,
            NullLogger<LlmProviderFactory>.Instance);
        return new LlmModelEndpointClient(factory, providers, NullLogger<LlmModelEndpointClient>.Instance);
    }

    private LlmProviderSetting Provider(string providerId, string? apiVersion = "v1") => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = BaseUrl, ApiVersion = apiVersion,
        ProtectedApiKey = _protector.Protect(ApiKey), RequiresApiKey = true, IsEnabled = true, Priority = 1,
    };

    private static FuncHttpMessageHandler Answering(HttpStatusCode status, string body) =>
        new((_, _) => Task.FromResult(Json(status, body)));

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };
}
