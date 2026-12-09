// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Speech;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The voice status route with a fake local speech service (configured on this machine) behind the client: with nothing stored the
/// service is asked with the defaults (spoken replies on); ready when the service lists the voice model (also with the switch for
/// spoken replies off, which is part of the answer), voice not installed, unreachable, refused, not configured with speech off; no key
/// is ever sent; the route needs the session and no guard header (a GET).
/// </summary>
[TestFixture]
public class VoiceStatusApiTests
{
    private const string VoicePath = "/api/speech/voice";
    private const string SettingsPath = "/api/speech/settings";
    private const string ServiceAddress = "http://127.0.0.1:5297/base/";
    private const string EngineWords = "engine-words-never-shown-4d6e";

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
        _service.Clear();
        _factory.SpeechModels.Set(SpeechModelInstallState.Ready);
        _answer = _ => Task.FromResult(Json(HttpStatusCode.OK, ModelsWith("supertonic-3-int8")));
    }

    [Test]
    public async Task Nothing_stored_asks_the_configured_service_with_the_defaults_and_without_a_key()
    {
        var status = await GetAsync();

        AssertStatus(status, true, null, true, "supertonic:F1");
        var request = _service.Requests.Single();
        request.Uri.ShouldBe(new Uri(ServiceAddress + "v1/models"));
        request.Authorization.ShouldBeNull();
    }

    [Test]
    public async Task With_speech_off_it_is_not_configured_and_the_service_is_not_asked()
    {
        await ConfigureAsync(new { engine = "None" });

        AssertStatus(await GetAsync(), false, "NotConfigured", true, "supertonic:F1");
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_service_that_lists_the_voice_is_ready_also_with_the_switch_off()
    {
        await ConfigureAsync(new { engine = "LocalStt", spokenReplies = false, replyVoice = "supertonic:F5" });

        var status = await GetAsync();

        AssertStatus(status, true, null, false, "supertonic:F5");
        _service.Requests.Single().Uri.ShouldBe(new Uri(ServiceAddress + "v1/models"));
    }

    [Test]
    public async Task A_service_without_the_voice_is_not_ready_voice_not_installed()
    {
        await ConfigureAsync(new { engine = "LocalStt" });
        _answer = _ => Task.FromResult(Json(HttpStatusCode.OK, ModelsWith("parakeet")));

        AssertStatus(await GetAsync(), false, "VoiceNotInstalled", true, "supertonic:F1");
    }

    [Test]
    public async Task A_service_that_does_not_answer_is_unreachable_and_its_words_never_come_back()
    {
        await ConfigureAsync(new { engine = "LocalStt" });
        _answer = _ => throw new HttpRequestException(EngineWords);

        var response = await _client.GetAsync(VoicePath);

        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(EngineWords);
        AssertStatus(JsonDocument.Parse(text).RootElement, false, "Unreachable", true, "supertonic:F1");
    }

    [Test]
    public async Task A_service_that_answers_an_error_is_refused()
    {
        await ConfigureAsync(new { engine = "LocalStt" });
        _answer = _ => Task.FromResult(Json(HttpStatusCode.Unauthorized, "{\"error\":\"" + EngineWords + "\"}"));

        var response = await _client.GetAsync(VoicePath);

        (await response.Content.ReadAsStringAsync()).ShouldNotContain(EngineWords);
        AssertStatus(JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement, false, "Refused", true, "supertonic:F1");
    }

    [TestCase(SpeechModelInstallState.Installing, "ModelsInstalling", "Installing")]
    [TestCase(SpeechModelInstallState.FailedWillRetry, "ModelsInstallRetrying", "FailedWillRetry")]
    public async Task A_missing_voice_while_the_models_are_installed_names_the_installation(
        SpeechModelInstallState state, string reason, string models)
    {
        await ConfigureAsync(new { engine = "LocalStt" });
        _factory.SpeechModels.Set(state);
        _answer = _ => Task.FromResult(Json(HttpStatusCode.OK, ModelsWith("parakeet")));

        var status = await GetAsync();

        AssertStatus(status, false, reason, true, "supertonic:F1", models);
    }

    [Test]
    public async Task Without_a_session_the_route_is_401_and_a_get_needs_no_guard_header()
    {
        using var anonymous = _factory.CreateGuardedClient();
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        (await anonymous.GetAsync(VoicePath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await unguarded.GetAsync(VoicePath)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static string ModelsWith(string id) => "{\"object\":\"list\",\"data\":[{\"id\":\"" + id + "\"}]}";

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private async Task ConfigureAsync(object settings) =>
        (await _client.PutAsJsonAsync(SettingsPath, settings)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private async Task<JsonElement> GetAsync()
    {
        var response = await _client.GetAsync(VoicePath);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private static void AssertStatus(
        JsonElement body, bool ready, string? reason, bool spokenReplies, string voice, string models = "Ready")
    {
        body.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["ready", "reason", "spokenReplies", "replyVoice", "models"], ignoreOrder: true);
        body.GetProperty("models").GetString().ShouldBe(models);
        body.GetProperty("ready").GetBoolean().ShouldBe(ready);
        if (reason is null)
        {
            body.GetProperty("reason").ValueKind.ShouldBe(JsonValueKind.Null);
        }
        else
        {
            body.GetProperty("reason").GetString().ShouldBe(reason);
        }

        body.GetProperty("spokenReplies").GetBoolean().ShouldBe(spokenReplies);
        body.GetProperty("replyVoice").GetString().ShouldBe(voice);
    }
}
