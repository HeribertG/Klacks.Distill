// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Speech;
using Klacks.Distill.Tests.Application;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The client of the local cleanup service: the OpenAI-compatible body as measured (two messages, temperature, output tokens, thinking
/// off, no streaming, prompt cache on) to the completions route below the address with no key; an answer is taken only when it finished
/// with "stop" and holds text, with the reported tokens; every other answer, an error status, an answer over the cap and an exception are
/// a failure logged by type only; a cancelled caller gets the cancellation; the health check is ready only on success.
/// </summary>
[TestFixture]
public class LocalCleanupClientTests
{
    private const string Address = "http://127.0.0.1:8090/";
    private const string Marker = "transcript-marker-7c";

    private static readonly DateTimeOffset Now = new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);
    private static readonly SpeechCleanupRequest Request = new("openwhispr-text-edit-2b", "system text", "<transcript>\n" + Marker + "\n</transcript>", 512, 0);

    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp() => _logs = new LogCapture();

    [Test]
    public async Task The_request_is_the_measured_chat_completion_and_the_answer_brings_its_tokens()
    {
        JsonElement body = default;
        Uri? uri = null;
        var handler = new FuncHttpMessageHandler(async (request, token) =>
        {
            uri = request.RequestUri;
            request.Headers.Authorization.ShouldBeNull();
            body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token)).RootElement.Clone();
            return Answer("{\"choices\":[{\"finish_reason\":\"stop\",\"message\":{\"content\":\"Sauber.\"}}],\"usage\":{\"prompt_tokens\":159,\"completion_tokens\":19}}");
        });

        var completion = await Client(handler).CompleteAsync(Address, Request, CancellationToken.None);

        completion.ShouldBe(new SpeechCleanupCompletion("Sauber.", 159, 19));
        uri.ShouldBe(new Uri("http://127.0.0.1:8090/v1/chat/completions"));
        body.GetProperty("model").GetString().ShouldBe("openwhispr-text-edit-2b");
        body.GetProperty("messages")[0].GetProperty("role").GetString().ShouldBe("system");
        body.GetProperty("messages")[0].GetProperty("content").GetString().ShouldBe("system text");
        body.GetProperty("messages")[1].GetProperty("role").GetString().ShouldBe("user");
        body.GetProperty("messages")[1].GetProperty("content").GetString().ShouldBe(Request.UserText);
        body.GetProperty("temperature").GetDouble().ShouldBe(0);
        body.GetProperty("max_tokens").GetInt32().ShouldBe(512);
        body.GetProperty("stream").GetBoolean().ShouldBeFalse();
        body.GetProperty("cache_prompt").GetBoolean().ShouldBeTrue();
        body.GetProperty("chat_template_kwargs").GetProperty("enable_thinking").GetBoolean().ShouldBeFalse();
    }

    [TestCase("{\"choices\":[{\"finish_reason\":\"length\",\"message\":{\"content\":\"Abgeschn\"}}]}")]
    [TestCase("{\"choices\":[{\"finish_reason\":\"stop\",\"message\":{\"content\":\"\",\"reasoning_content\":\"denke\"}}]}")]
    [TestCase("{\"choices\":[{\"finish_reason\":\"stop\",\"message\":{\"content\":null}}]}")]
    [TestCase("{\"choices\":[]}")]
    [TestCase("[]")]
    [TestCase("not json")]
    public async Task An_answer_that_is_cut_off_thinking_only_empty_or_broken_is_a_failure(string answer)
    {
        var completion = await Client(new FuncHttpMessageHandler((_, _) => Task.FromResult(Answer(answer))))
            .CompleteAsync(Address, Request, CancellationToken.None);

        completion.Content.ShouldBeNull();
    }

    [Test]
    public async Task An_error_status_and_an_answer_over_the_cap_are_failures()
    {
        (await Client(new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))))
            .CompleteAsync(Address, Request, CancellationToken.None)).Content.ShouldBeNull();
        var huge = "{\"choices\":[{\"finish_reason\":\"stop\",\"message\":{\"content\":\"" + new string('a', 70 * 1024) + "\"}}]}";
        (await Client(new FuncHttpMessageHandler((_, _) => Task.FromResult(Answer(huge))))
            .CompleteAsync(Address, Request, CancellationToken.None)).Content.ShouldBeNull();
    }

    [Test]
    public async Task An_exception_is_a_failure_logged_by_its_type_only()
    {
        var handler = new FuncHttpMessageHandler((_, _) => throw new HttpRequestException("exception-marker " + Marker));

        (await Client(handler).CompleteAsync(Address, Request, CancellationToken.None)).ShouldBe(SpeechCleanupCompletion.Failed);

        var logged = string.Join(Environment.NewLine, _logs.AllText);
        logged.ShouldContain(nameof(HttpRequestException));
        logged.ShouldNotContain(Marker);
        logged.ShouldNotContain("127.0.0.1");
    }

    [Test]
    public async Task A_cancelled_caller_gets_the_cancellation()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var handler = new FuncHttpMessageHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Answer("{}");
        });

        await Should.ThrowAsync<OperationCanceledException>(() => Client(handler).CompleteAsync(Address, Request, cancelled.Token));
    }

    [TestCase(HttpStatusCode.OK, true)]
    [TestCase(HttpStatusCode.ServiceUnavailable, false)]
    public async Task The_health_check_is_ready_only_on_success(HttpStatusCode status, bool ready)
    {
        Uri? uri = null;
        var handler = new FuncHttpMessageHandler((request, _) =>
        {
            uri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status));
        });

        (await Client(handler).IsReadyAsync(Address, CancellationToken.None)).ShouldBe(ready);
        uri.ShouldBe(new Uri("http://127.0.0.1:8090/health"));
    }

    [Test]
    public async Task A_service_that_does_not_answer_is_not_ready()
    {
        var handler = new FuncHttpMessageHandler((_, _) => throw new HttpRequestException("refused"));

        (await Client(handler).IsReadyAsync(Address, CancellationToken.None)).ShouldBeFalse();
    }

    private static HttpResponseMessage Answer(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, System.Net.Mime.MediaTypeNames.Application.Json) };

    private LocalCleanupClient Client(HttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler, disposeHandler: false));
        return new LocalCleanupClient(factory, new CapturingLogger<LocalCleanupClient>(_logs), new ManualTimeProvider(Now));
    }
}
