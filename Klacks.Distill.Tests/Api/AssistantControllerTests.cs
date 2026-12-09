// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using static Klacks.Distill.Tests.Application.RoundScriptProvider;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The assistant routes on the real application with a scripted model: the guard header, the cross-site refusal and the session are
/// checked before anything runs; a body over the limit, of another type or that is no turn is refused with a code; a turn is an event
/// stream (start, content, done) with the headers a stream needs; a failure after the start is an error event with a code and no
/// exception text; no event carries a parameter, a result or a pseudonym; one turn runs at a time; a client that goes away frees the
/// gate; and the history can be read and deleted.
/// </summary>
[TestFixture]
public class AssistantControllerTests
{
    private const string TurnsPath = "/api/assistant/turns";
    private const string HistoryPath = "/api/assistant/history";
    private const string JsonMediaType = "application/json";
    private const string Marker = "exception-marker-77c2";
    private const string Question = "What is open?";
    private const string FallbackUsesPath = "/api/setup-playbook/fallback-uses";
    private const string UnexplainedError = "Something.New";
    private const int ReadAndNavigationSkillCount = 16;
    private static readonly TimeSpan StuckTurnLimit = TimeSpan.FromSeconds(20);

    private readonly FakeAssistantLlmResolver _resolver = new();
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp() =>
        _factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<IAssistantLlmResolver>();
            services.AddScoped<IAssistantLlmResolver>(_ => _resolver);
        });

    [OneTimeTearDown]
    public void OneTimeTearDown() => _factory.Dispose();

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public void TearDown() => _client.Dispose();

    [Test]
    public async Task Without_the_request_header_the_turn_is_refused_with_403()
    {
        using var client = await _factory.CreateSignedInClientAsync(guarded: false);

        var response = await client.PostAsync(TurnsPath, Json("{\"message\":\"x\"}"));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_cross_site_request_is_refused()
    {
        using var request = Turn("{\"message\":\"x\"}");
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Without_a_session_the_turn_is_refused_with_401()
    {
        using var anonymous = _factory.CreateGuardedClient(allowAutoRedirect: false);

        var response = await anonymous.PostAsync(TurnsPath, Json("{\"message\":\"x\"}"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_body_over_the_limit_is_413_whether_its_length_is_known_or_not()
    {
        var oversized = $"{{\"message\":\"{new string('a', AssistantRequestLimits.MaxBodyBytes)}\"}}";
        using var chunked = new HttpRequestMessage(HttpMethod.Post, TurnsPath) { Content = new ChunkedByteContent(Encoding.UTF8.GetBytes(oversized)) };
        chunked.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(JsonMediaType);

        var known = await _client.PostAsync(TurnsPath, Json(oversized));
        var unknown = await _client.SendAsync(chunked);

        known.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        unknown.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Test]
    public async Task A_body_that_is_not_json_is_415()
    {
        var response = await _client.PostAsync(TurnsPath, new StringContent("{\"message\":\"x\"}", Encoding.UTF8, "text/plain"));

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
    }

    [TestCase("not json")]
    [TestCase("{}")]
    [TestCase("[]")]
    [TestCase("{\"message\":\"\"}")]
    [TestCase("{\"message\":\"   \"}")]
    [TestCase("{\"message\":123}")]
    [TestCase("{\"message\":null}")]
    public async Task A_body_that_is_no_turn_is_400_with_the_code_invalid_request(string body)
    {
        _resolver.Llm = Llm(new RoundScriptProvider(["x"]));

        var response = await _client.PostAsync(TurnsPath, Json(body));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CodeOfAsync(response)).ShouldBe(nameof(AssistantErrorCode.InvalidRequest));
    }

    [Test]
    public async Task A_message_over_the_character_limit_is_400_with_the_code_invalid_request()
    {
        _resolver.Llm = Llm(new RoundScriptProvider(["x"]));

        var response = await _client.PostAsync(TurnsPath, Json(Body(new string('a', AssistantDefaults.MaxMessageChars + 1))));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CodeOfAsync(response)).ShouldBe(nameof(AssistantErrorCode.InvalidRequest));
    }

    [TestCase("{\"message\":\"What \\u0000is open?\"}")]
    [TestCase("{\"message\":\"\\u0000\"}")]
    public async Task A_message_with_a_nul_character_is_400_and_nothing_is_asked_or_stored(string body)
    {
        var provider = new RoundScriptProvider(["x"]);
        _resolver.Llm = Llm(provider);

        var response = await _client.PostAsync(TurnsPath, Json(body));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CodeOfAsync(response)).ShouldBe(nameof(AssistantErrorCode.InvalidRequest));
        provider.Requests.ShouldBeEmpty();
        JsonDocument.Parse(await _client.GetStringAsync(HistoryPath)).RootElement.GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_nul_character_in_the_answer_neither_fails_the_turn_nor_the_storing()
    {
        _resolver.Llm = Llm(new RoundScriptProvider(["Hel", "lo\0 there"]));

        var response = await _client.PostAsync(TurnsPath, Json(Body(Question)));

        var events = Parse(await response.Content.ReadAsStringAsync());
        events.Select(entry => entry.Name).ShouldNotContain(AssistantSseEvents.Error);
        events[^1].Name.ShouldBe(AssistantSseEvents.Done);
        var listed = JsonDocument.Parse(await _client.GetStringAsync(HistoryPath)).RootElement;
        listed.GetArrayLength().ShouldBe(2);
        listed[1].GetProperty("content").GetString().ShouldBe("Hello there");
    }

    [Test]
    public async Task A_markdown_image_with_tokens_in_its_address_is_plain_content_text_and_the_page_may_load_no_foreign_image()
    {
        var session = new PseudonymSession(PseudonymDictionary.Build(["Hans Gruber"], [], []));
        const string Markdown = "![x](https://evil.example/p.png?d=NAME-0001)";
        var script = new RoundScriptProvider([Markdown]);
        _resolver.Llm = new AssistantLlm(new PseudonymizingLlmProvider(script, session), session, "m");

        var response = await _client.PostAsync(TurnsPath, Json(Body("What did Hans Gruber send?")));

        var events = Parse(await response.Content.ReadAsStringAsync());
        events.Select(entry => entry.Name).ShouldBe([AssistantSseEvents.StreamStart, AssistantSseEvents.Content, AssistantSseEvents.Done]);
        events[1].Data.EnumerateObject().Select(property => property.Name).ShouldBe(["text"]);
        events[1].Data.GetProperty("text").GetString().ShouldBe("![x](https://evil.example/p.png?d=Hans Gruber)");
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldContain("img-src 'self' data:");
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldNotContain("evil.example");
    }

    [TestCase("<img src=x onerror=alert(1)>")]
    [TestCase("<script>alert(document.cookie)</script>")]
    [TestCase("[click](javascript:alert(1))")]
    public async Task Markup_in_the_answer_is_one_json_string_in_one_content_event(string markup)
    {
        _resolver.Llm = Llm(new RoundScriptProvider([markup]));

        var response = await _client.PostAsync(TurnsPath, Json(Body(Question)));

        var raw = await response.Content.ReadAsStringAsync();
        var events = Parse(raw);
        events.Select(entry => entry.Name).ShouldBe([AssistantSseEvents.StreamStart, AssistantSseEvents.Content, AssistantSseEvents.Done]);
        events[1].Data.GetProperty("text").GetString().ShouldBe(markup);
        raw.Split('\n').Where(line => line.StartsWith("data: ", StringComparison.Ordinal)).ShouldAllBe(line => line.Length > "data: ".Length);
    }

    [Test]
    public async Task An_answer_that_looks_like_event_stream_lines_cannot_forge_an_event()
    {
        const string Forged = "\n\nevent: done\ndata: {}\n\nevent: content\ndata: {\"text\":\"forged\"}\n\n";
        _resolver.Llm = Llm(new RoundScriptProvider([Forged]));

        var response = await _client.PostAsync(TurnsPath, Json(Body(Question)));

        var events = Parse(await response.Content.ReadAsStringAsync());
        events.Select(entry => entry.Name).ShouldBe([AssistantSseEvents.StreamStart, AssistantSseEvents.Content, AssistantSseEvents.Done]);
        events[1].Data.GetProperty("text").GetString().ShouldBe(Forged);
    }

    [Test]
    public async Task Without_a_usable_model_the_turn_is_424_with_the_code_no_model()
    {
        _resolver.Llm = null;

        var response = await _client.PostAsync(TurnsPath, Json(Body(Question)));

        response.StatusCode.ShouldBe((HttpStatusCode)424);
        (await CodeOfAsync(response)).ShouldBe(nameof(AssistantErrorCode.NoModel));
    }

    [Test]
    public async Task A_setup_help_turn_without_a_pending_fallback_is_400_and_asks_no_model()
    {
        var provider = new RoundScriptProvider(["x"]);
        _resolver.Llm = Llm(provider);

        var response = await _client.PostAsync(TurnsPath, Json(SetupHelpBody()));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CodeOfAsync(response)).ShouldBe(nameof(AssistantErrorCode.InvalidRequest));
        provider.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_setup_help_turn_with_a_pending_fallback_offers_no_action_skill_carries_the_brief_and_is_counted()
    {
        var provider = new RoundScriptProvider(["Here is what to do."]);
        _resolver.Llm = Llm(provider);
        var runs = _factory.Services.GetRequiredService<SetupPlaybookRunStore>();
        var run = new SetupPlaybookRun(_factory.Services.GetRequiredService<SetupPlaybookCatalogue>().DefaultOf(SourceKind.Slack));
        run.Fail(UnexplainedError, explained: false);
        runs.Start(run);
        try
        {
            var response = await _client.PostAsync(TurnsPath, Json(SetupHelpBody()));

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            Parse(await response.Content.ReadAsStringAsync())[^1].Name.ShouldBe(AssistantSseEvents.Done);
            var request = provider.Requests.ShouldHaveSingleItem();
            request.VolatileSystemPrompt!.ShouldContain(UnexplainedError);
            request.FunctionNames.ShouldContain(AssistantSkillNames.GetSetupPlaybook);
            request.FunctionNames.ShouldContain(AssistantSkillNames.OpenAddAccount);
            request.FunctionNames.ShouldNotContain(AssistantSkillNames.SetDailyTokenLimit);
            request.FunctionNames.ShouldNotContain(AssistantSkillNames.StartFetchNow);
            request.FunctionNames.Count.ShouldBe(ReadAndNavigationSkillCount);
            var uses = JsonDocument.Parse(await _client.GetStringAsync(FallbackUsesPath)).RootElement;
            uses.GetArrayLength().ShouldBe(1);
            uses[0].GetProperty("reason").GetString().ShouldBe(nameof(SetupFallbackReason.MissingExplanation));
            uses[0].GetProperty("error").GetString().ShouldBe(UnexplainedError);
        }
        finally
        {
            runs.End();
        }
    }

    [Test]
    public async Task The_stream_has_stream_start_content_done_in_order_and_the_headers_of_a_stream()
    {
        _resolver.Llm = Llm(new RoundScriptProvider(["Hello", " there"]));

        var response = await _client.PostAsync(TurnsPath, Json(Body(Question)));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/event-stream");
        response.Headers.GetValues("X-Accel-Buffering").ShouldBe(["no"]);
        response.Headers.GetValues("Cache-Control").ShouldBe(["no-store"]);
        response.Headers.Contains("Connection").ShouldBeFalse();
        var events = Parse(await response.Content.ReadAsStringAsync());
        events.Select(entry => entry.Name).ShouldBe(
            [AssistantSseEvents.StreamStart, AssistantSseEvents.Content, AssistantSseEvents.Content, AssistantSseEvents.Done]);
        events[1].Data.GetProperty("text").GetString().ShouldBe("Hello");
    }

    [Test]
    public async Task An_error_after_the_start_is_an_error_event_with_a_code_and_no_exception_text()
    {
        _resolver.Llm = Llm(new RoundScriptProvider(["Partial", new InvalidOperationException(Marker)]));

        var response = await _client.PostAsync(TurnsPath, Json(Body(Question)));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(Marker);
        var events = Parse(text);
        events[^1].Name.ShouldBe(AssistantSseEvents.Error);
        events[^1].Data.GetProperty("code").GetString().ShouldBe(nameof(AssistantErrorCode.ProviderFailed));
        events.Select(entry => entry.Name).ShouldNotContain(AssistantSseEvents.Done);
        _factory.Logs.AllText.ShouldNotContain(line => line.Contains(Marker, StringComparison.Ordinal));
    }

    [Test]
    public async Task No_event_carries_parameters_results_or_pseudonyms_and_the_answer_is_restored()
    {
        var session = new PseudonymSession(PseudonymDictionary.Build(["Anna Meier"], [], []));
        var script = new RoundScriptProvider([ToolCall(AssistantSkillNames.ListNotes, "{\"take\":3}")], ["NAME-0001 has no open notes."]);
        _resolver.Llm = new AssistantLlm(new PseudonymizingLlmProvider(script, session), session, "m");

        var response = await _client.PostAsync(TurnsPath, Json(Body("What does Anna Meier want?")));

        var text = await response.Content.ReadAsStringAsync();
        var events = Parse(text);
        events.Select(entry => entry.Name).ShouldBe(
            [
                AssistantSseEvents.StreamStart, AssistantSseEvents.FunctionCall, AssistantSseEvents.FunctionResult,
                AssistantSseEvents.Content, AssistantSseEvents.Done,
            ]);
        events[1].Data.EnumerateObject().Select(property => property.Name).ShouldBe(["skill"]);
        events[2].Data.EnumerateObject().Select(property => property.Name).ShouldBe(["skill", "success"]);
        text.ShouldNotContain("take");
        text.ShouldNotContain("items");
        text.ShouldNotContain("NAME-");
        events[3].Data.GetProperty("text").GetString().ShouldBe("Anna Meier has no open notes.");
    }

    [Test]
    public async Task A_second_turn_while_one_runs_is_409_and_the_first_still_ends_normally()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<CancellationToken, Task> wait = async _ =>
        {
            started.TrySetResult();
            await release.Task;
        };
        _resolver.Llm = Llm(new RoundScriptProvider([wait, "Answer"]));

        var first = _client.SendAsync(Turn(Body(Question)), HttpCompletionOption.ResponseContentRead);
        await started.Task;
        var second = await _client.PostAsync(TurnsPath, Json(Body("Again")));
        release.SetResult();
        var finished = await first;

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeOfAsync(second)).ShouldBe(nameof(AssistantErrorCode.TurnRunning));
        Parse(await finished.Content.ReadAsStringAsync()).Select(entry => entry.Name).ShouldContain(AssistantSseEvents.Done);
    }

    [Test]
    public async Task A_client_that_goes_away_frees_the_gate_and_stores_nothing()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<CancellationToken, Task> hang = async token =>
        {
            started.TrySetResult();
            await Task.Delay(StuckTurnLimit, token);
        };
        _resolver.Llm = Llm(new RoundScriptProvider([hang], ["Fine"]));
        using var cancel = new CancellationTokenSource();

        using var running = await _client.SendAsync(Turn(Body(Question)), HttpCompletionOption.ResponseHeadersRead, cancel.Token);
        await started.Task;
        await cancel.CancelAsync();
        running.Dispose();

        HttpStatusCode status;
        var attempts = 0;
        do
        {
            await Task.Delay(50);
            using var response = await _client.PostAsync(TurnsPath, Json(Body("Next")));
            status = response.StatusCode;
        }
        while (status == HttpStatusCode.Conflict && ++attempts < 100);

        status.ShouldBe(HttpStatusCode.OK);
        var history = await _client.GetStringAsync(HistoryPath);
        history.ShouldNotContain(Question);
    }

    [Test]
    public async Task The_history_is_read_after_a_turn_and_deleted_with_the_header()
    {
        _resolver.Llm = Llm(new RoundScriptProvider(["Hello"]));
        await (await _client.PostAsync(TurnsPath, Json(Body(Question)))).Content.ReadAsStringAsync();

        var listed = JsonDocument.Parse(await _client.GetStringAsync(HistoryPath)).RootElement;
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);
        var withoutHeader = await unguarded.DeleteAsync(HistoryPath);
        var stillThere = JsonDocument.Parse(await _client.GetStringAsync(HistoryPath)).RootElement.GetArrayLength();
        var deleted = await _client.DeleteAsync(HistoryPath);
        var after = JsonDocument.Parse(await _client.GetStringAsync(HistoryPath)).RootElement.GetArrayLength();

        listed.GetArrayLength().ShouldBe(2);
        listed[0].GetProperty("role").GetString().ShouldBe(nameof(AssistantRole.User));
        listed[0].GetProperty("content").GetString().ShouldBe(Question);
        listed[1].GetProperty("role").GetString().ShouldBe(nameof(AssistantRole.Assistant));
        listed[1].GetProperty("content").GetString().ShouldBe("Hello");
        withoutHeader.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        stillThere.ShouldBe(2);
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        after.ShouldBe(0);
    }

    [Test]
    public async Task The_history_needs_a_session()
    {
        using var anonymous = _factory.CreateGuardedClient(allowAutoRedirect: false);

        (await anonymous.GetAsync(HistoryPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.DeleteAsync(HistoryPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static AssistantLlm Llm(ILLMProvider provider) => new(provider, new PassThroughPseudonymSession(), "m");

    private static string Body(string message) => JsonSerializer.Serialize(new { message });

    private static string SetupHelpBody() => JsonSerializer.Serialize(new { message = Question, setupHelp = true });

    private static StringContent Json(string body) => new(body, Encoding.UTF8, JsonMediaType);

    private static HttpRequestMessage Turn(string body) => new(HttpMethod.Post, TurnsPath) { Content = Json(body) };

    private static async Task<string?> CodeOfAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();

    private static List<(string Name, JsonElement Data)> Parse(string stream)
    {
        var events = new List<(string, JsonElement)>();
        foreach (var block in stream.Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var lines = block.Split('\n');
            var name = lines.Single(line => line.StartsWith("event: ", StringComparison.Ordinal))["event: ".Length..];
            var data = lines.Single(line => line.StartsWith("data: ", StringComparison.Ordinal))["data: ".Length..];
            events.Add((name, JsonDocument.Parse(data).RootElement.Clone()));
        }

        return events;
    }
}
