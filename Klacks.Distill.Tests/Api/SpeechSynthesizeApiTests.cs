// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Infrastructure.Speech;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Speech synthesis on the real server (which enforces the body limit) with a fake local speech service behind the client: one
/// sentence comes back as audio; what is forwarded (the prepared text, the stored voice, the stored key as a bearer token, no Origin
/// although the browser sent one); every refusal in its order (401, 403 without the guard header, 403 cross-site, 415, 413 by length
/// and chunked, 400 for language, length and a broken body); 204 for markup only; 409, 429 (Retry-After) and 502 with the kind of
/// failure and never the service's words; the route works with the switch off; a stored address the rule refuses is not used; and that
/// neither the text nor the key reaches a log.
/// </summary>
[TestFixture]
public class SpeechSynthesizeApiTests
{
    private const string SynthesizePath = "/api/speech/synthesize";
    private const string SettingsPath = "/api/speech/settings";
    private const string ServiceAddress = "https://stt.example.org:8443/base/";
    private const string ApiKey = "tts-synth-key-5c1d-marker";
    private const string EngineWords = "engine-words-never-shown-2b9c";
    private const string TextMarker = "sentence-marker-9a30";
    private const string ErrorsProperty = "errors";
    private const int OneByteOver = 1;
    private const int ArabicLigatureCharacter = 0xFDFA;

    private static readonly string[] TraceCategories =
        ["Microsoft", "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "System.Net.Http", "Klacks"];

    private static readonly string[] LoggingExempt = ["Microsoft.AspNetCore.Hosting.Diagnostics"];

    private static readonly byte[] Audio = TestWav.Build(TestWav.PcmFormat, 1, 44100, 16);

    private Func<CapturedSttRequest, Task<HttpResponseMessage>> _answer = null!;
    private FakeLocalSttService _service = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _service = new FakeLocalSttService((request, _) => _answer(request));
        _factory = DistillApiFactory.StartOnKestrel(services =>
        {
            services.AddLogging(logging =>
            {
                logging.SetMinimumLevel(LogLevel.Trace);
                foreach (var category in TraceCategories)
                {
                    logging.AddFilter(category, LogLevel.Trace);
                }
            });
            services.AddHttpClient(LocalSttContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _service);
        });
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
        _answer = _ => Task.FromResult(Wav());
    }

    [Test]
    public async Task Without_the_request_header_synthesis_is_403_and_nothing_is_sent()
    {
        await ConfigureAsync();
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        var response = await unguarded.PostAsJsonAsync(SynthesizePath, new { text = "Hallo Welt.", language = "de" });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_cross_site_request_is_refused_and_nothing_is_sent()
    {
        await ConfigureAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, SynthesizePath) { Content = JsonBody("Hallo Welt.", "de") };
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Without_a_session_it_is_refused_and_nothing_is_sent()
    {
        await ConfigureAsync();
        using var anonymous = _factory.CreateGuardedClient();

        var response = await anonymous.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_sentence_comes_back_as_audio_wav_with_no_store()
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe(SpeechRules.WavMediaType);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe(Audio);
    }

    [TestCase("de")]
    [TestCase("en")]
    [TestCase("fr")]
    [TestCase("it")]
    public async Task The_prepared_text_the_voice_and_the_language_are_forwarded_with_the_stored_key_and_no_origin(string language)
    {
        await ConfigureAsync(withKey: true);
        using var request = new HttpRequestMessage(HttpMethod.Post, SynthesizePath) { Content = JsonBody("**Hallo** NAME-0003.", language) };
        request.Headers.Add("Origin", "http://127.0.0.1:5080");
        request.Headers.Add("Referer", "http://127.0.0.1:5080/notes");

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var forwarded = _service.Requests.Single();
        forwarded.Method.ShouldBe(HttpMethod.Post);
        forwarded.Uri.ShouldBe(new Uri(ServiceAddress + "v1/audio/speech"));
        forwarded.Authorization.ShouldBe($"Bearer {ApiKey}");
        foreach (var name in new[] { "Origin", "Cookie", "Referer", "X-Distill-Request" })
        {
            forwarded.HeaderNames.ShouldNotContain(name, StringComparer.OrdinalIgnoreCase);
        }

        using var body = JsonDocument.Parse(forwarded.Body!);
        body.RootElement.GetProperty("input").GetString().ShouldBe($"Hallo {SpeechSynthesisRules.WithheldWord[language]}.");
        body.RootElement.GetProperty("voice").GetString().ShouldBe("supertonic:F1");
        body.RootElement.GetProperty("language").GetString().ShouldBe(language);
    }

    [Test]
    public async Task The_route_works_with_the_switch_off()
    {
        await ConfigureAsync();
        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", spokenReplies = false, replyVoice = "supertonic:M2" })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Eine Probe.", "de"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(_service.Requests.Single().Body!);
        body.RootElement.GetProperty("voice").GetString().ShouldBe("supertonic:M2");
    }

    [Test]
    public async Task Engine_none_is_409_not_configured_and_nothing_is_sent()
    {
        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "None" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        await ShouldBeFailureAsync(response, HttpStatusCode.Conflict, "NotConfigured");
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_stored_http_lan_address_is_refused_at_call_time_and_nothing_is_sent()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO speech_setting (id, engine, local_stt_url, updated_utc) VALUES (1, 1, 'http://192.168.1.10:5095/', now())");
        }

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        await ShouldBeFailureAsync(response, HttpStatusCode.Conflict, "NotConfigured");
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Only_markup_is_204_and_nothing_is_sent()
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, JsonBody("---", "de"));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Voice_not_installed_is_409_with_its_kind()
    {
        await ConfigureAsync();
        _answer = _ => Task.FromResult(Json(HttpStatusCode.ServiceUnavailable, "{\"error\":{\"code\":\"model_not_installed\",\"message\":\"" + EngineWords + "\"}}"));

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        await ShouldBeFailureAsync(response, HttpStatusCode.Conflict, "VoiceNotInstalled");
    }

    [TestCase("5", "5")]
    [TestCase("1000000", "3600")]
    public async Task Busy_is_429_with_retry_after(string sent, string expected)
    {
        await ConfigureAsync();
        _answer = _ =>
        {
            var busy = Json(HttpStatusCode.TooManyRequests, "{\"error\":{\"code\":\"busy\",\"message\":\"" + EngineWords + "\"}}");
            busy.Headers.TryAddWithoutValidation("Retry-After", sent);
            return Task.FromResult(busy);
        };

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        await ShouldBeFailureAsync(response, HttpStatusCode.TooManyRequests, "Busy");
        response.Headers.GetValues("Retry-After").Single().ShouldBe(expected);
    }

    [TestCase(HttpStatusCode.InternalServerError, "Refused")]
    [TestCase(HttpStatusCode.Unauthorized, "Refused")]
    public async Task Other_errors_are_502_with_the_kind(HttpStatusCode status, string kind)
    {
        await ConfigureAsync();
        _answer = _ => Task.FromResult(Json(status, "{\"error\":{\"message\":\"" + EngineWords + "\"}}"));

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        await ShouldBeFailureAsync(response, HttpStatusCode.BadGateway, kind);
    }

    [Test]
    public async Task No_answer_is_502_unreachable_and_no_answer_body_contains_the_text_or_the_stt_message()
    {
        await ConfigureAsync(withKey: true);
        _answer = _ => throw new HttpRequestException(EngineWords + ApiKey + TextMarker);

        var response = await _client.PostAsync(SynthesizePath, JsonBody(TextMarker + " bleibt hier.", "de"));

        await ShouldBeFailureAsync(response, HttpStatusCode.BadGateway, "Unreachable");
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(TextMarker);
        text.ShouldNotContain(ApiKey);
    }

    [TestCase("xx")]
    [TestCase("DE")]
    [TestCase("")]
    public async Task A_language_outside_de_en_fr_it_is_400_and_nothing_is_sent(string language)
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", language));

        await ShouldBeRefusedWithAsync(response, "Language");
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Text_over_400_characters_is_400_and_the_limit_itself_is_accepted()
    {
        await ConfigureAsync();

        var over = await _client.PostAsync(SynthesizePath, JsonBody(new string('a', SpeechSynthesisRules.MaxTextChars + OneByteOver), "de"));
        var atLimit = await _client.PostAsync(SynthesizePath, JsonBody(new string('a', SpeechSynthesisRules.MaxTextChars), "de"));

        await ShouldBeRefusedWithAsync(over, "Text");
        atLimit.StatusCode.ShouldBe(HttpStatusCode.OK);
        _service.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_text_within_the_limit_that_grows_beyond_it_once_it_is_prepared_is_400_and_nothing_is_sent()
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, JsonBody(new string((char)ArabicLigatureCharacter, SpeechSynthesisRules.MaxTextChars), "de"));

        await ShouldBeRefusedWithAsync(response, "Text");
        _service.Requests.Count.ShouldBe(0);
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task A_blank_text_is_400(string text)
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, JsonBody(text, "de"));

        await ShouldBeRefusedWithAsync(response, "Text");
    }

    [TestCase("not json")]
    [TestCase("[]")]
    [TestCase("{\"text\":5}")]
    public async Task A_broken_body_is_400_and_never_echoed(string body)
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, new StringContent(body, Encoding.UTF8, "application/json"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(body.Length > 2 ? body : "never-matches");
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Not_json_is_415()
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, new StringContent("{\"text\":\"a\",\"language\":\"de\"}", Encoding.UTF8, "text/plain"));

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_body_over_4_kb_is_413_and_nothing_is_sent()
    {
        await ConfigureAsync();
        var body = $"{{\"text\":\"{new string('a', SpeechSynthesisRules.MaxBodyBytes)}\",\"language\":\"de\"}}";

        var response = await _client.PostAsync(SynthesizePath, new StringContent(body, Encoding.UTF8, "application/json"));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_text_the_marker_and_the_key_never_reach_a_log_or_an_answer_also_with_every_category_at_trace()
    {
        await ConfigureAsync(withKey: true);

        var ok = await _client.PostAsync(SynthesizePath, JsonBody(TextMarker + " bleibt hier.", "de"));
        _answer = _ => throw new HttpRequestException(EngineWords + ApiKey + TextMarker);
        var failed = await _client.PostAsync(SynthesizePath, JsonBody(TextMarker + " bleibt hier.", "de"));
        await _client.PostAsync(SynthesizePath, JsonBody(new string('x', SpeechSynthesisRules.MaxTextChars) + TextMarker, "de"));

        var entries = _factory.Logs.Entries.Where(entry => !LoggingExempt.Contains(entry.Category)).ToList();
        entries.ShouldNotBeEmpty();
        var responses = new[] { await failed.Content.ReadAsStringAsync() };
        ok.StatusCode.ShouldBe(HttpStatusCode.OK);
        SecretLeakScan.FindLeak(
            [("speech key", ApiKey), ("sentence marker", TextMarker)],
            [],
            responses,
            entries).ShouldBeNull();
    }

    private static StringContent JsonBody(string text, string language) =>
        new(JsonSerializer.Serialize(new { text, language }), Encoding.UTF8, "application/json");

    private static HttpResponseMessage Wav() => new(HttpStatusCode.OK) { Content = new ByteArrayContent(Audio) };

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private async Task ConfigureAsync(bool withKey = false)
    {
        var settings = withKey
            ? (object)new { engine = "LocalStt", localSttUrl = ServiceAddress, apiKey = ApiKey }
            : new { engine = "LocalStt", localSttUrl = ServiceAddress };
        (await _client.PutAsJsonAsync(SettingsPath, settings)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task ShouldBeFailureAsync(HttpResponseMessage response, HttpStatusCode status, string kind)
    {
        response.StatusCode.ShouldBe(status);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(EngineWords);
        var body = JsonDocument.Parse(text).RootElement;
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["kind"]);
        body.GetProperty("kind").GetString().ShouldBe(kind);
    }

    private static async Task ShouldBeRefusedWithAsync(HttpResponseMessage response, string key)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty(ErrorsProperty);
        errors.EnumerateObject().Select(property => property.Name).ShouldContain(key);
    }
}
