// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Infrastructure.Speech;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The speech status: not configured with speech switched off; otherwise (the local engine stored, or by default with nothing stored)
/// the answer of the health route of the configured service (success is ready, an error status is refused, no answer is unreachable);
/// the health request carries no key and no browser header; the words of the service never come back; the route needs the session.
/// </summary>
[TestFixture]
public class SpeechStatusApiTests
{
    private const string StatusPath = "/api/speech/status";
    private const string SettingsPath = "/api/speech/settings";
    private const string ServiceAddress = "https://stt.example.org:8443/base/";
    private const string EngineWords = "engine-words-never-shown-5c0d";

    private Func<CapturedSttRequest, Task<HttpResponseMessage>> _answer = null!;
    private FakeLocalSttService _service = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _service = new FakeLocalSttService((request, _) => _answer(request));
        _factory = new DistillApiFactory(
            services => services.AddHttpClient(LocalSttContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _service),
            speechServiceUrl: ServiceAddress);
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        _service.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory.Logs.Clear();
        _service.Clear();
        _answer = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }

    [Test]
    public async Task Nothing_stored_asks_the_configured_service_with_the_local_engine()
    {
        var status = await GetAsync();

        AssertStatus(status, "LocalStt", true, null);
        _service.Requests.Single().Uri.ShouldBe(new Uri(ServiceAddress + "health"));
    }

    [Test]
    public async Task With_the_engine_off_it_is_not_configured_and_the_service_is_not_asked()
    {
        await ConfigureAsync("None");

        AssertStatus(await GetAsync(), "None", false, "NotConfigured");
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_service_that_answers_the_health_check_is_ready_with_a_null_reason()
    {
        await ConfigureAsync("LocalStt");

        var status = await GetAsync();

        AssertStatus(status, "LocalStt", true, null);
        var request = _service.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Get);
        request.Uri.ShouldBe(new Uri(ServiceAddress + "health"));
        request.Authorization.ShouldBeNull();
        foreach (var name in new[] { "Origin", "Cookie", "Referer", "Authorization" })
        {
            request.HeaderNames.ShouldNotContain(name, StringComparer.OrdinalIgnoreCase);
        }
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.InternalServerError)]
    public async Task A_service_that_answers_an_error_is_not_ready_refused_and_its_words_never_come_back(HttpStatusCode code)
    {
        await ConfigureAsync("LocalStt");
        _answer = _ => Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(EngineWords) });

        var response = await _client.GetAsync(StatusPath);

        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(EngineWords);
        AssertStatus(JsonDocument.Parse(text).RootElement, "LocalStt", false, "Refused");
        string.Join("\n", _factory.Logs.AllText).ShouldNotContain(EngineWords);
    }

    [Test]
    public async Task A_service_that_does_not_answer_is_not_ready_unreachable()
    {
        await ConfigureAsync("LocalStt");
        _answer = _ => throw new HttpRequestException(EngineWords);

        var response = await _client.GetAsync(StatusPath);

        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(EngineWords);
        AssertStatus(JsonDocument.Parse(text).RootElement, "LocalStt", false, "Unreachable");
    }

    [Test]
    public async Task Without_a_session_the_route_is_401()
    {
        using var anonymous = _factory.CreateGuardedClient();

        (await anonymous.GetAsync(StatusPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_get_needs_no_guard_header()
    {
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        (await unguarded.GetAsync(StatusPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task ConfigureAsync(string engine) =>
        (await _client.PutAsJsonAsync(SettingsPath, new { engine })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

    private async Task<JsonElement> GetAsync()
    {
        var response = await _client.GetAsync(StatusPath);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private static void AssertStatus(JsonElement status, string engine, bool ready, string? reason)
    {
        status.EnumerateObject().Select(property => property.Name).ShouldBe(["engine", "ready", "reason"], ignoreOrder: true);
        status.GetProperty("engine").GetString().ShouldBe(engine);
        status.GetProperty("ready").GetBoolean().ShouldBe(ready);
        status.GetProperty("reason").ValueKind.ShouldBe(reason is null ? JsonValueKind.Null : JsonValueKind.String);
        if (reason is not null)
        {
            status.GetProperty("reason").GetString().ShouldBe(reason);
        }
    }
}
