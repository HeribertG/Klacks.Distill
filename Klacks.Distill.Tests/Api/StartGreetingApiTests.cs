// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Greeting;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// <c>POST /api/assistant/welcome</c> on the real application with a scripted model: the guard header, the cross-site refusal and
/// the session are checked first, then the content type, the size and the body (400 InvalidRequest); the owner's setting Off is 204;
/// the first greeting of the day is full and the next ones short; a model answer is shown, a missing model is a template and not an
/// error; the greeting leaves no history, takes no turn lock and writes the usage of its call.
/// </summary>
[TestFixture]
public class StartGreetingApiTests
{
    private const string WelcomePath = "/api/assistant/welcome";
    private const string SettingsPath = "/api/settings";
    private const string HistoryPath = "/api/assistant/history";
    private const string JsonMediaType = "application/json";
    private const string Greeting = "Good morning. Nothing urgent is open right now.";
    private const int ReportedInput = 310;
    private const int ReportedOutput = 25;

    private readonly FakeAssistantLlmResolver _resolver = new();
    private readonly FixedStartGreetingFirstStepReader _firstStep = new();
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<IAssistantLlmResolver>();
            services.AddScoped<IAssistantLlmResolver>(_ => _resolver);
            services.RemoveAll<IStartGreetingFirstStepReader>();
            services.AddScoped<IStartGreetingFirstStepReader>(_ => _firstStep);
        });
        _client = await _factory.CreateSignedInClientAsync();
        _resolver.Llm = null;
        _firstStep.Step = StartGreetingFirstStep.None;
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Without_the_request_header_the_greeting_is_refused_with_403()
    {
        using var client = await _factory.CreateSignedInClientAsync(guarded: false);

        (await client.PostAsync(WelcomePath, Json("{\"language\":\"en\"}"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_cross_site_request_is_refused()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, WelcomePath) { Content = Json("{\"language\":\"en\"}") };
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        (await _client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Without_a_session_the_greeting_is_refused_with_401()
    {
        using var anonymous = _factory.CreateGuardedClient(allowAutoRedirect: false);

        (await anonymous.PostAsync(WelcomePath, Json("{\"language\":\"en\"}"))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_body_that_is_not_json_is_415_and_a_body_over_the_limit_is_413()
    {
        var notJson = await _client.PostAsync(WelcomePath, new StringContent("{\"language\":\"en\"}", Encoding.UTF8, "text/plain"));
        var oversized = await _client.PostAsync(
            WelcomePath, Json($"{{\"language\":\"en\",\"x\":\"{new string('a', AssistantRequestLimits.MaxBodyBytes)}\"}}"));

        notJson.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        oversized.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [TestCase("not json")]
    [TestCase("{}")]
    [TestCase("[]")]
    [TestCase("null")]
    [TestCase("{\"language\":null}")]
    [TestCase("{\"language\":\"\"}")]
    [TestCase("{\"language\":\"xx\"}")]
    [TestCase("{\"language\":\"DE\"}")]
    [TestCase("{\"language\":\"de \"}")]
    [TestCase("{\"language\":1}")]
    [TestCase("{\"language\":\"de\",\"sinceUtc\":\"not a time\"}")]
    [TestCase("{\"language\":\"de\",\"sinceUtc\":5}")]
    public async Task A_body_that_is_no_greeting_request_is_400_with_the_code_invalid_request(string body)
    {
        var provider = UseModel(GreetingScriptProvider.Says(Greeting));

        var response = await _client.PostAsync(WelcomePath, Json(body));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("InvalidRequest");
        provider.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_wrong_method_on_the_route_is_404()
    {
        (await _client.GetAsync(WelcomePath)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task With_the_greeting_switched_off_the_answer_is_204_and_nothing_is_asked()
    {
        await SetModeAsync("Off");
        var provider = UseModel(GreetingScriptProvider.Says(Greeting));

        var response = await _client.PostAsync(WelcomePath, Json("{\"language\":\"en\"}"));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        provider.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Without_a_model_the_answer_is_a_full_template_with_the_reason_no_model_and_the_wire_shape_of_the_contract()
    {
        var response = await _client.PostAsync(WelcomePath, Json("{\"language\":\"de\"}"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await ReadAsync(response);
        body.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["kind", "source", "text", "daypart", "facts", "fallbackReason", "tokens", "day"], ignoreOrder: true);
        body.GetProperty("kind").GetString().ShouldBe("Full");
        body.GetProperty("source").GetString().ShouldBe("Template");
        body.GetProperty("text").ValueKind.ShouldBe(JsonValueKind.Null);
        body.GetProperty("fallbackReason").GetString().ShouldBe("NoModel");
        new[] { "Morning", "Afternoon", "Evening" }.ShouldContain(body.GetProperty("daypart").GetString());
        body.GetProperty("facts").EnumerateObject().Select(property => property.Name).ShouldBe(
            ["newNotes", "openNotes", "dueToday", "dueTomorrow", "overdue", "urgent", "failingAccounts", "signInLost", "firstStep"], ignoreOrder: true);
        body.GetProperty("facts").GetProperty("openNotes").GetInt32().ShouldBe(0);
        body.GetProperty("facts").GetProperty("signInLost").GetBoolean().ShouldBeFalse();
        body.GetProperty("facts").GetProperty("firstStep").GetString().ShouldBe("None");
        body.GetProperty("tokens").GetProperty("input").GetInt32().ShouldBe(0);
        body.GetProperty("tokens").GetProperty("output").GetInt32().ShouldBe(0);
        DateOnly.ParseExact(body.GetProperty("day").GetString()!, "yyyy-MM-dd").ShouldBe(await TodayAsync());
    }

    [Test]
    public async Task A_fresh_installation_is_welcomed_with_its_first_step_as_a_template_without_asking_the_model()
    {
        var provider = UseModel(GreetingScriptProvider.Says(Greeting));
        _firstStep.Step = StartGreetingFirstStep.ConnectSource;

        var body = await ReadAsync(await _client.PostAsync(WelcomePath, Json("{\"language\":\"de\"}")));

        body.GetProperty("kind").GetString().ShouldBe("Full");
        body.GetProperty("source").GetString().ShouldBe("Template");
        body.GetProperty("facts").GetProperty("firstStep").GetString().ShouldBe("ConnectSource");
        provider.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_fresh_installation_without_any_model_or_source_is_told_to_connect_an_ai_provider_first()
    {
        using var factory = new DistillApiFactory();
        using var client = await factory.CreateSignedInClientAsync();

        var body = await ReadAsync(await client.PostAsync(WelcomePath, Json("{\"language\":\"en\"}")));

        body.GetProperty("facts").GetProperty("firstStep").GetString().ShouldBe("ConnectAi");
    }

    [Test]
    public async Task The_model_greeting_is_shown_its_tokens_are_stored_and_the_next_greeting_of_the_day_is_short()
    {
        var provider = UseModel(GreetingScriptProvider.Says(Greeting, ReportedInput, ReportedOutput));

        var first = await ReadAsync(await _client.PostAsync(WelcomePath, Json("{\"language\":\"en\",\"sinceUtc\":\"2026-01-01T00:00:00Z\"}")));
        var second = await ReadAsync(await _client.PostAsync(WelcomePath, Json("{\"language\":\"en\"}")));

        first.GetProperty("kind").GetString().ShouldBe("Full");
        first.GetProperty("source").GetString().ShouldBe("Model");
        first.GetProperty("text").GetString().ShouldBe(Greeting);
        first.GetProperty("fallbackReason").ValueKind.ShouldBe(JsonValueKind.Null);
        first.GetProperty("tokens").GetProperty("input").GetInt32().ShouldBe(ReportedInput);
        first.GetProperty("tokens").GetProperty("output").GetInt32().ShouldBe(ReportedOutput);
        second.GetProperty("kind").GetString().ShouldBe("Short");
        second.GetProperty("source").GetString().ShouldBe("Template");
        second.GetProperty("fallbackReason").ValueKind.ShouldBe(JsonValueKind.Null);
        provider.Requests.Count.ShouldBe(1);
        (await _client.GetFromJsonAsync<JsonElement>(SettingsPath)).GetProperty("tokensUsedToday").GetInt32().ShouldBe(ReportedInput + ReportedOutput);
    }

    [Test]
    public async Task With_the_template_only_setting_the_model_is_never_asked()
    {
        await SetModeAsync("TemplateOnly");
        var provider = UseModel(GreetingScriptProvider.Says(Greeting));

        var body = await ReadAsync(await _client.PostAsync(WelcomePath, Json("{\"language\":\"fr\"}")));

        body.GetProperty("kind").GetString().ShouldBe("Full");
        body.GetProperty("source").GetString().ShouldBe("Template");
        body.GetProperty("fallbackReason").ValueKind.ShouldBe(JsonValueKind.Null);
        provider.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_greeting_is_not_stored_in_the_history_and_a_running_turn_does_not_refuse_it()
    {
        UseModel(GreetingScriptProvider.Says(Greeting));
        var gate = _factory.Services.GetRequiredService<AssistantTurnGate>();
        gate.TryEnter().ShouldBeTrue();
        try
        {
            var response = await _client.PostAsync(WelcomePath, Json("{\"language\":\"it\"}"));

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }
        finally
        {
            gate.Exit();
        }

        JsonDocument.Parse(await _client.GetStringAsync(HistoryPath)).RootElement.GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_wrong_answer_of_the_model_is_a_template_with_the_reason_rejected_and_not_an_error()
    {
        UseModel(GreetingScriptProvider.Says("You have 99 notes.", ReportedInput, ReportedOutput));

        var response = await _client.PostAsync(WelcomePath, Json("{\"language\":\"en\"}"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await ReadAsync(response);
        body.GetProperty("source").GetString().ShouldBe("Template");
        body.GetProperty("text").ValueKind.ShouldBe(JsonValueKind.Null);
        body.GetProperty("fallbackReason").GetString().ShouldBe("Rejected");
        body.GetProperty("tokens").GetProperty("input").GetInt32().ShouldBe(ReportedInput);
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, JsonMediaType);

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private GreetingScriptProvider UseModel(GreetingScriptProvider provider)
    {
        _resolver.Llm = new AssistantLlm(provider, new PassThroughPseudonymSession(), "greeting-model");
        return provider;
    }

    private async Task SetModeAsync(string mode)
    {
        var current = await _client.GetFromJsonAsync<JsonElement>(SettingsPath);
        (await _client.PutAsJsonAsync(
            SettingsPath,
            new { noteLanguage = current.GetProperty("noteLanguage").GetString(), dailyTokenBudget = current.GetProperty("dailyTokenBudget").GetInt32(), startGreeting = mode }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<DateOnly> TodayAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return scope.ServiceProvider.GetRequiredService<IDistillClock>().Today;
    }
}
