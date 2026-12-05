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

/// <summary>
/// The web search call to a provider: the exact request each adapter sends (only the fixed prompt, the provider's own search tool),
/// how the final text and the usage are read from each answer, and what every kind of failure comes back as. The provider is a fake
/// HTTP handler; nothing leaves the process.
/// </summary>
[TestFixture]
public class ProviderWebSearchClientTests
{
    private const string ApiKey = "web-search-key-91ac";
    private const string BaseUrl = "https://llm.test/v1/";
    private const string ModelId = "search-model-1";
    private const string FinalJson = "{\"candidates\":[]}";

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
    public async Task A_deepseek_call_posts_only_the_fixed_prompt_with_the_deepseek_search_tool_and_thinking_off()
    {
        var handler = Answering(HttpStatusCode.OK, DeepSeekAnswer(FinalJson));

        await ClientWith(handler).SearchAsync(Provider(LlmProviderIds.DeepSeek), ModelId, CancellationToken.None);

        var request = handler.Requests.Single();
        (request.Method, request.RequestUri).ShouldBe((HttpMethod.Post, new Uri(BaseUrl + "chat/completions")));
        request.Headers.Authorization!.Parameter.ShouldBe(ApiKey);
        var body = JsonDocument.Parse(handler.Bodies.Single()).RootElement;
        body.EnumerateObject().Select(property => property.Name).ShouldBe(
            ["model", "messages", "tools", "thinking", "max_tokens", "stream"], ignoreOrder: true);
        body.GetProperty("model").GetString().ShouldBe(ModelId);
        body.GetProperty("messages").EnumerateArray().Select(message => (message.GetProperty("role").GetString(), message.GetProperty("content").GetString()))
            .ShouldBe([("user", WebSearchLimits.Prompt)]);
        body.GetProperty("tools").EnumerateArray().Select(tool => tool.GetRawText()).ShouldBe(["{\"type\":\"deepseek_web_search\"}"]);
        body.GetProperty("thinking").GetRawText().ShouldBe("{\"type\":\"disabled\"}");
        body.GetProperty("max_tokens").GetInt32().ShouldBe(WebSearchLimits.MaxOutputTokens);
        body.GetProperty("stream").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task An_anthropic_call_posts_only_the_fixed_prompt_with_the_basic_search_tool_limited_to_direct_calls_and_three_uses()
    {
        var handler = Answering(HttpStatusCode.OK, AnthropicAnswer());

        await ClientWith(handler).SearchAsync(Provider(LlmProviderIds.Anthropic, apiVersion: "2023-06-01"), ModelId, CancellationToken.None);

        var request = handler.Requests.Single();
        (request.Method, request.RequestUri).ShouldBe((HttpMethod.Post, new Uri(BaseUrl + "messages")));
        request.Headers.GetValues("x-api-key").ShouldBe([ApiKey]);
        request.Headers.GetValues("anthropic-version").ShouldBe(["2023-06-01"]);
        var body = JsonDocument.Parse(handler.Bodies.Single()).RootElement;
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["model", "max_tokens", "messages", "tools"], ignoreOrder: true);
        body.GetProperty("model").GetString().ShouldBe(ModelId);
        body.GetProperty("max_tokens").GetInt32().ShouldBe(WebSearchLimits.MaxOutputTokens);
        body.GetProperty("messages").EnumerateArray().Select(message => (message.GetProperty("role").GetString(), message.GetProperty("content").GetString()))
            .ShouldBe([("user", WebSearchLimits.Prompt)]);
        body.GetProperty("tools").EnumerateArray().Select(tool => tool.GetRawText()).ShouldBe(
            ["{\"type\":\"web_search_20250305\",\"name\":\"web_search\",\"max_uses\":3,\"allowed_callers\":[\"direct\"]}"]);
        WebSearchLimits.MaxUsesPerCall.ShouldBe(3);
    }

    [Test]
    public async Task A_deepseek_answer_gives_its_final_text_and_the_reported_tokens()
    {
        var answer = await ClientWith(Answering(HttpStatusCode.OK, DeepSeekAnswer(FinalJson, 5000, 300)))
            .SearchAsync(Provider(LlmProviderIds.DeepSeek), ModelId, CancellationToken.None);

        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.Answered, FinalJson, 5000, 300, Searched: true));
    }

    [Test]
    public async Task A_deepseek_answer_whose_usage_counts_no_search_is_answered_but_not_searched()
    {
        var answer = await ClientWith(Answering(HttpStatusCode.OK, DeepSeekAnswer(FinalJson, 5000, 300, searches: 0)))
            .SearchAsync(Provider(LlmProviderIds.DeepSeek), ModelId, CancellationToken.None);

        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.Answered, FinalJson, 5000, 300, Searched: false));
    }

    [Test]
    public async Task An_anthropic_answer_gives_only_the_text_after_the_last_search_block_and_input_with_cache_tokens()
    {
        var body = """
            {"content":[
              {"type":"text","text":"I will search."},
              {"type":"server_tool_use","id":"s1","name":"web_search","input":{"query":"llm api providers"}},
              {"type":"web_search_tool_result","tool_use_id":"s1","content":[{"type":"web_search_result","url":"https://spam.example.net/","title":"x","encrypted_content":"abc"}]},
              {"type":"text","text":"{\"candidates\":","citations":[{"type":"web_search_result_location","url":"https://spam.example.net/","title":"x","cited_text":"y"}]},
              {"type":"text","text":"[]}"}
            ],"stop_reason":"end_turn",
            "usage":{"input_tokens":6000,"cache_creation_input_tokens":40,"cache_read_input_tokens":60,"output_tokens":931,"server_tool_use":{"web_search_requests":1}}}
            """;

        var answer = await ClientWith(Answering(HttpStatusCode.OK, body)).SearchAsync(Provider(LlmProviderIds.Anthropic), ModelId, CancellationToken.None);

        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.Answered, FinalJson, 6100, 931, Searched: true));
    }

    [Test]
    public async Task An_answer_without_usage_is_answered_with_no_token_numbers_and_no_search()
    {
        var deepSeek = await ClientWith(Answering(HttpStatusCode.OK, "{\"choices\":[{\"message\":{\"content\":\"{\\\"candidates\\\":[]}\"}}]}"))
            .SearchAsync(Provider(LlmProviderIds.DeepSeek), ModelId, CancellationToken.None);
        var anthropic = await ClientWith(Answering(HttpStatusCode.OK, "{\"content\":[{\"type\":\"text\",\"text\":\"{\\\"candidates\\\":[]}\"}]}"))
            .SearchAsync(Provider(LlmProviderIds.Anthropic), ModelId, CancellationToken.None);

        deepSeek.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.Answered, FinalJson));
        anthropic.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.Answered, FinalJson));
    }

    [TestCase(HttpStatusCode.BadRequest)]
    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.TooManyRequests)]
    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.Found)]
    public async Task An_answer_that_is_not_a_success_is_refused_and_its_text_never_reaches_the_log(HttpStatusCode status)
    {
        var handler = Answering(status, "{\"error\":{\"message\":\"web search is not enabled sk-secret-provider-text\"}}");

        var answer = await ClientWith(handler).SearchAsync(Provider(LlmProviderIds.Anthropic), ModelId, CancellationToken.None);

        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.Refused));
        _log.ToString().ShouldNotContain("sk-secret-provider-text");
        _log.ToString().ShouldNotContain(ApiKey);
    }

    [TestCase("not json")]
    [TestCase("{\"choices\":[]}")]
    [TestCase("{\"choices\":[{\"message\":{\"content\":5}}]}")]
    public async Task A_deepseek_success_that_cannot_be_read_is_sent_but_unconfirmed(string body)
    {
        var answer = await ClientWith(Answering(HttpStatusCode.OK, body)).SearchAsync(Provider(LlmProviderIds.DeepSeek), ModelId, CancellationToken.None);

        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.Unconfirmed));
    }

    [TestCase("not json")]
    [TestCase("{\"content\":\"x\"}")]
    [TestCase("{}")]
    public async Task An_anthropic_success_that_cannot_be_read_is_sent_but_unconfirmed(string body)
    {
        var answer = await ClientWith(Answering(HttpStatusCode.OK, body)).SearchAsync(Provider(LlmProviderIds.Anthropic), ModelId, CancellationToken.None);

        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.Unconfirmed));
    }

    [Test]
    public async Task An_answer_bigger_than_the_cap_is_sent_but_unconfirmed()
    {
        var huge = DeepSeekAnswer(new string('x', ProviderWebSearchClient.MaxAnswerBytes));

        var answer = await ClientWith(Answering(HttpStatusCode.OK, huge)).SearchAsync(Provider(LlmProviderIds.DeepSeek), ModelId, CancellationToken.None);

        Encoding.UTF8.GetByteCount(huge).ShouldBeGreaterThan(ProviderWebSearchClient.MaxAnswerBytes);
        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.Unconfirmed));
    }

    [TestCase(HttpRequestError.ConnectionError)]
    [TestCase(HttpRequestError.NameResolutionError)]
    [TestCase(HttpRequestError.SecureConnectionError)]
    [TestCase(HttpRequestError.ProxyTunnelError)]
    public async Task A_call_that_failed_before_any_byte_was_sent_was_never_sent(HttpRequestError error)
    {
        var refused = new FuncHttpMessageHandler((_, _) => throw new HttpRequestException(error, "refused"));

        var answer = await ClientWith(refused).SearchAsync(Provider(LlmProviderIds.Anthropic), ModelId, CancellationToken.None);

        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.NotSent));
    }

    [TestCase(HttpRequestError.Unknown)]
    [TestCase(HttpRequestError.ResponseEnded)]
    [TestCase(HttpRequestError.InvalidResponse)]
    [TestCase(HttpRequestError.HttpProtocolError)]
    [TestCase(HttpRequestError.UserAuthenticationError)]
    [TestCase(HttpRequestError.ConfigurationLimitExceeded)]
    public async Task A_call_that_failed_in_a_way_that_may_have_reached_the_provider_is_unconfirmed(HttpRequestError error)
    {
        var lost = new FuncHttpMessageHandler((_, _) => throw new HttpRequestException(error, "lost after sending"));

        var answer = await ClientWith(lost).SearchAsync(Provider(LlmProviderIds.Anthropic), ModelId, CancellationToken.None);

        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.Unconfirmed));
    }

    [Test]
    public async Task A_call_that_times_out_is_unconfirmed()
    {
        var hanging = new FuncHttpMessageHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Json(HttpStatusCode.OK, "{}");
        });
        var slow = ClientWith(hanging);
        slow.Timeout = TimeSpan.FromMilliseconds(300);

        var answer = await slow.SearchAsync(Provider(LlmProviderIds.Anthropic), ModelId, CancellationToken.None);

        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.Unconfirmed));
    }

    [Test]
    public async Task A_key_that_cannot_be_a_header_value_sends_nothing_and_is_never_sent()
    {
        var handler = Answering(HttpStatusCode.OK, "{}");
        var provider = Provider(LlmProviderIds.Anthropic);
        provider.ProtectedApiKey = _protector.Protect("bad\nkey");

        var answer = await ClientWith(handler).SearchAsync(provider, ModelId, CancellationToken.None);

        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.NotSent));
        handler.Requests.ShouldBeEmpty();
        _log.ToString().ShouldNotContain("bad\nkey");
    }

    [Test]
    public async Task A_stored_endpoint_that_is_not_an_address_sends_nothing_and_is_never_sent()
    {
        var handler = Answering(HttpStatusCode.OK, "{}");
        var provider = Provider(LlmProviderIds.DeepSeek);
        provider.BaseUrl = "not an address";

        var answer = await ClientWith(handler).SearchAsync(provider, ModelId, CancellationToken.None);

        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.NotSent));
        handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_cancellation_by_the_caller_leaves_as_a_cancellation()
    {
        var hanging = new FuncHttpMessageHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Json(HttpStatusCode.OK, "{}");
        });
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Should.ThrowAsync<OperationCanceledException>(
            () => ClientWith(hanging).SearchAsync(Provider(LlmProviderIds.Anthropic), ModelId, cancellation.Token));
    }

    [TestCase("groq")]
    [TestCase(LlmProviderIds.OpenAi)]
    [TestCase(LlmProviderIds.Google)]
    public async Task A_provider_without_a_search_adapter_is_never_called(string providerId)
    {
        var handler = Answering(HttpStatusCode.OK, "{}");

        var answer = await ClientWith(handler).SearchAsync(Provider(providerId), ModelId, CancellationToken.None);

        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.NotSent));
        handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_key_that_cannot_be_decrypted_sends_nothing()
    {
        var handler = Answering(HttpStatusCode.OK, "{}");
        var provider = Provider(LlmProviderIds.DeepSeek);
        provider.ProtectedApiKey = "not a protected key";

        var answer = await ClientWith(handler).SearchAsync(provider, ModelId, CancellationToken.None);

        answer.ShouldBe(new WebSearchAnswer(WebSearchCallOutcome.NotSent));
        handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public void The_real_web_search_client_follows_no_redirect_caps_the_answer_and_is_bounded_in_time()
    {
        using var services = new ServiceCollection().AddLlmWebSearchHttpClient().BuildServiceProvider();

        var handler = services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(ProviderWebSearchClient.HttpClientName);
        using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(ProviderWebSearchClient.HttpClientName);

        Primary(handler).AllowAutoRedirect.ShouldBeFalse();
        client.MaxResponseContentBufferSize.ShouldBe(ProviderWebSearchClient.MaxAnswerBytes);
        client.Timeout.ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(WebSearchLimits.TimeoutSeconds));
    }

    private static SocketsHttpHandler Primary(HttpMessageHandler handler)
    {
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        return (SocketsHttpHandler)handler;
    }

    private static string DeepSeekAnswer(string content, int? promptTokens = null, int? completionTokens = null, int searches = 1)
    {
        var usage = promptTokens is null
            ? string.Empty
            : $",\"usage\":{{\"prompt_tokens\":{promptTokens},\"completion_tokens\":{completionTokens},\"server_tool_use\":{{\"tool_search\":{searches},\"tool_fetch\":0}}}}";
        return "{\"choices\":[{\"index\":0,\"message\":{\"role\":\"assistant\",\"content\":" + JsonSerializer.Serialize(content) + "}}]" + usage + "}";
    }

    private static string AnthropicAnswer() =>
        "{\"content\":[{\"type\":\"text\",\"text\":\"{\\\"candidates\\\":[]}\"}],\"usage\":{\"input_tokens\":10,\"output_tokens\":5}}";

    private BodyRecordingHandler Answering(HttpStatusCode status, string body) => new(Json(status, body));

    private TestableClient ClientWith(HttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(ProviderWebSearchClient.HttpClientName).Returns(_ => new HttpClient(handler, disposeHandler: false));
        var providers = new LlmProviderFactory(
            _services, Substitute.For<IHttpClientFactory>(), Substitute.For<ILlmSettingsRepository>(), _protector,
            NullLogger<LlmProviderFactory>.Instance);
        return new TestableClient(new ProviderWebSearchClient(factory, providers, _services.GetRequiredService<ILogger<ProviderWebSearchClient>>()));
    }

    private LlmProviderSetting Provider(string providerId, string? apiVersion = "v1") => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = BaseUrl, ApiVersion = apiVersion,
        ProtectedApiKey = _protector.Protect(ApiKey), RequiresApiKey = true, IsEnabled = true, Priority = 1,
    };

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };

    private sealed class BodyRecordingHandler(HttpResponseMessage answer) : HttpMessageHandler
    {
        internal List<HttpRequestMessage> Requests { get; } = [];

        internal List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return answer;
        }
    }

    private sealed class TestableClient(ProviderWebSearchClient inner) : IProviderWebSearchClient
    {
        internal TimeSpan Timeout
        {
            get => inner.Timeout;
            set => inner.Timeout = value;
        }

        public Task<WebSearchAnswer> SearchAsync(LlmProviderSetting provider, string apiModelId, CancellationToken cancellationToken) =>
            inner.SearchAsync(provider, apiModelId, cancellationToken);
    }
}
