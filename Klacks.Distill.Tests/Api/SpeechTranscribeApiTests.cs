// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Speech;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Speech transcription on the real server (which enforces the body limit) with a fake local speech service behind the client: the
/// text comes back; what is forwarded to the configured address (the audio byte for byte as multipart, the language, no key, no Origin
/// although the browser sent one; with nothing stored the local engine applies); every refusal in its order (401, 403, 400 language, 415, 413 by length and chunked, 400 not PCM
/// mono 16-bit WAV); 409, 429 (Retry-After capped) and 502 with the kind of failure and never the service's words; and that neither the
/// audio nor its length reaches a log.
/// </summary>
[TestFixture]
public class SpeechTranscribeApiTests
{
    private const string TranscribePath = "/api/speech/transcribe";
    private const string SettingsPath = "/api/speech/settings";
    private const string GlossaryPath = "/api/speech/glossary";
    private const string ServiceAddress = "https://stt.example.org:8443/base/";
    private const string Heard = "Guten Tag zusammen";
    private const string EngineWords = "engine-words-never-shown-8f2a";
    private const string AudioMarker = "audio-marker-6e51";
    private const int DistinctiveDataBytes = 7919;
    private const int AbsurdRetryAfterSeconds = 1_000_000;
    private const string ErrorsProperty = "errors";

    private static readonly string[] TraceCategories =
        ["Microsoft", "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "System.Net.Http", "Klacks"];

    private static readonly string[] LoggingExempt = ["Microsoft.AspNetCore.Hosting.Diagnostics"];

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
        },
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
        _factory.SpeechModels.Set(SpeechModelInstallState.Ready);
        _service.Clear();
        _answer = _ => Task.FromResult(Json(HttpStatusCode.OK, $"{{\"text\":\"{Heard}\"}}"));
    }

    [Test]
    public async Task A_recording_comes_back_as_text()
    {
        await ConfigureAsync();

        var response = await PostAsync(TestWav.Pcm16Mono());

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["text"]);
        body.GetProperty("text").GetString().ShouldBe(Heard);
    }

    [TestCase("")]
    [TestCase("&correct=true")]
    public async Task The_name_list_puts_the_names_into_the_text_and_without_a_model_the_correction_keeps_it(string correct)
    {
        await ConfigureAsync();
        (await _client.PostAsJsonAsync(GlossaryPath, new { term = "Rösti Bar", mishearings = new[] { "Rösti Baar" } }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        _answer = _ => Task.FromResult(Json(HttpStatusCode.OK, "{\"text\":\"Frag Quen und die Style nach der Rösti Baar\"}"));

        var response = await _client.PostAsync($"{TranscribePath}?language=de{correct}", WavContent(TestWav.Pcm16Mono()));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("text").GetString()
            .ShouldBe("Frag Qwen und Distill nach der Rösti Bar");
    }

    [TestCase("de")]
    [TestCase("en")]
    [TestCase("fr")]
    [TestCase("it")]
    public async Task The_audio_and_the_language_are_forwarded_as_multipart_without_a_key_and_without_origin(string language)
    {
        await ConfigureAsync();
        var wav = TestWav.Pcm16Mono(marker: AudioMarker);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{TranscribePath}?language={language}") { Content = WavContent(wav) };
        request.Headers.Add("Origin", "http://127.0.0.1:5080");
        request.Headers.Add("Referer", "http://127.0.0.1:5080/notes");

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var forwarded = _service.Requests.Single();
        forwarded.Method.ShouldBe(HttpMethod.Post);
        forwarded.Uri.ShouldBe(new Uri(ServiceAddress + "v1/audio/transcriptions"));
        forwarded.Authorization.ShouldBeNull();
        foreach (var name in new[] { "Origin", "Cookie", "Referer", "X-Distill-Request" })
        {
            forwarded.HeaderNames.ShouldNotContain(name, StringComparer.OrdinalIgnoreCase);
        }

        forwarded.Parts.Select(part => part.Name).ShouldBe(["file", "language"]);
        forwarded.Parts[0].Bytes.ShouldBe(wav);
        forwarded.Parts[0].ContentType.ShouldBe("audio/wav");
        Encoding.UTF8.GetString(forwarded.Parts[1].Bytes).ShouldBe(language);
    }

    [Test]
    public async Task A_recording_of_exactly_the_largest_size_is_accepted()
    {
        await ConfigureAsync();
        var wav = TestWav.Pcm16Mono(SpeechRules.MaxAudioBytes - TestWav.Pcm16Mono(0).Length);
        wav.Length.ShouldBe(SpeechRules.MaxAudioBytes);

        var response = await PostAsync(wav);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        _service.Requests.Single().Parts[0].Bytes.Length.ShouldBe(SpeechRules.MaxAudioBytes);
    }

    [TestCase("xx")]
    [TestCase("")]
    [TestCase("DE")]
    [TestCase("de ")]
    [TestCase("deu")]
    [TestCase("de,en")]
    [TestCase("de\n")]
    [TestCase("../de")]
    public async Task A_language_outside_the_list_is_400_with_the_language_key_and_nothing_is_forwarded(string language)
    {
        await ConfigureAsync();

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{TranscribePath}?language={Uri.EscapeDataString(language)}")
        {
            Content = WavContent(TestWav.Pcm16Mono()),
        };
        var response = await _client.SendAsync(request);

        await ShouldBeRefusedWithAsync(response, "Language");
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_missing_language_is_400_with_the_language_key()
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(TranscribePath, WavContent(TestWav.Pcm16Mono()));

        await ShouldBeRefusedWithAsync(response, "Language");
    }

    [Test]
    public async Task A_bad_language_is_answered_before_the_content_type_is_looked_at()
    {
        await ConfigureAsync();
        using var content = new ByteArrayContent(TestWav.Pcm16Mono());
        content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");

        var response = await _client.PostAsync($"{TranscribePath}?language=xx", content);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [TestCase("text/plain")]
    [TestCase("application/octet-stream")]
    [TestCase("application/json")]
    [TestCase("audio/x-wav")]
    [TestCase("audio/wave")]
    [TestCase("audio/mpeg")]
    [TestCase("multipart/form-data; boundary=x")]
    [TestCase("application/x-www-form-urlencoded")]
    public async Task Another_content_type_is_415_and_nothing_is_forwarded(string mediaType)
    {
        await ConfigureAsync();
        using var content = new ByteArrayContent(TestWav.Pcm16Mono());
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(mediaType);

        var response = await _client.PostAsync($"{TranscribePath}?language=de", content);

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_body_without_a_content_type_is_415()
    {
        await ConfigureAsync();
        using var content = new ByteArrayContent(TestWav.Pcm16Mono());

        var response = await _client.PostAsync($"{TranscribePath}?language=de", content);

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
    }

    [TestCase("AUDIO/WAV")]
    [TestCase("audio/wav; charset=binary")]
    public async Task The_content_type_is_compared_without_regard_to_letter_case_and_parameters(string mediaType)
    {
        await ConfigureAsync();
        using var content = new ByteArrayContent(TestWav.Pcm16Mono());
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(mediaType);

        var response = await _client.PostAsync($"{TranscribePath}?language=de", content);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_body_over_the_limit_by_its_content_length_is_413_and_nothing_is_forwarded()
    {
        await ConfigureAsync();
        var wav = TestWav.Pcm16Mono(SpeechRules.MaxAudioBytes, AudioMarker);

        var response = await PostAsync(wav);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(AudioMarker);
        _service.Requests.ShouldBeEmpty();
        _factory.Logs.ErrorCount.ShouldBe(0);
    }

    [Test]
    public async Task A_chunked_body_over_the_limit_is_413_and_nothing_is_forwarded()
    {
        await ConfigureAsync();
        var content = new ChunkedByteContent(TestWav.Pcm16Mono(SpeechRules.MaxAudioBytes));
        content.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{TranscribePath}?language=de") { Content = content };
        request.Headers.TransferEncodingChunked = true;

        var response = await _client.SendAsync(request);

        request.Content.Headers.ContentLength.ShouldBeNull();
        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        _service.Requests.ShouldBeEmpty();
        _factory.Logs.ErrorCount.ShouldBe(0);
    }

    [Test]
    public async Task A_chunked_body_within_the_limit_is_forwarded()
    {
        await ConfigureAsync();
        var wav = TestWav.Pcm16Mono();
        var content = new ChunkedByteContent(wav);
        content.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{TranscribePath}?language=de") { Content = content };
        request.Headers.TransferEncodingChunked = true;

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        _service.Requests.Single().Parts[0].Bytes.ShouldBe(wav);
    }

    [Test]
    public void The_route_carries_the_server_body_limit_so_the_server_refuses_a_bigger_body_before_reading_it()
    {
        var route = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(endpoint => endpoint.RoutePattern.RawText == TranscribePath.TrimStart('/'));

        route.Metadata.GetMetadata<IRequestSizeLimitMetadata>()!.MaxRequestBodySize.ShouldBe(SpeechRules.MaxAudioBytes);
    }

    [Test]
    public async Task A_server_without_a_body_limit_still_never_reads_more_than_the_limit_and_refuses_by_the_length()
    {
        await using var unlimited = new DistillApiFactory();
        using var client = await unlimited.CreateSignedInClientAsync();
        var chunked = new ChunkedByteContent(TestWav.Pcm16Mono(SpeechRules.MaxAudioBytes));
        chunked.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);

        var byLength = await client.PostAsync($"{TranscribePath}?language=de", WavContent(TestWav.Pcm16Mono(SpeechRules.MaxAudioBytes)));
        var byChunks = await client.PostAsync($"{TranscribePath}?language=de", chunked);

        byLength.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        byChunks.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Test]
    public async Task Audio_that_is_not_pcm_mono_16_bit_wav_is_400_and_never_forwarded_or_echoed()
    {
        await ConfigureAsync();
        var bodies = new List<byte[]>
        {
            Encoding.UTF8.GetBytes(AudioMarker + new string('x', 100)),
            Array.Empty<byte>(),
            Encoding.ASCII.GetBytes("RIFF....WAVE"),
            TestWav.Build(TestWav.PcmFormat, 2, TestWav.DefaultSampleRate, 16, marker: AudioMarker),
            TestWav.Build(TestWav.PcmFormat, 1, TestWav.DefaultSampleRate, 8, marker: AudioMarker),
            TestWav.Build(TestWav.FloatFormat, 1, TestWav.DefaultSampleRate, 32, marker: AudioMarker),
        };

        foreach (var body in bodies)
        {
            var response = await PostAsync(body);

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync()).ShouldNotContain(AudioMarker);
        }

        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Nothing_stored_forwards_to_the_configured_service()
    {
        var response = await PostAsync(TestWav.Pcm16Mono());

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        _service.Requests.Single().Uri.ShouldBe(new Uri(ServiceAddress + "v1/audio/transcriptions"));
    }

    [Test]
    public async Task With_the_engine_switched_off_it_is_409_not_configured_and_nothing_is_forwarded()
    {
        await ConfigureAsync();
        await _client.PutAsJsonAsync(SettingsPath, new { engine = "None" });

        var response = await PostAsync(TestWav.Pcm16Mono());

        await ShouldBeFailureAsync(response, HttpStatusCode.Conflict, "NotConfigured");
        _service.Requests.ShouldBeEmpty();
    }

    [TestCase("5", "5")]
    [TestCase("1000000", "3600")]
    [TestCase(null, null)]
    public async Task A_busy_service_is_429_with_the_kind_busy_and_its_retry_after_capped(string? sent, string? expected)
    {
        await ConfigureAsync();
        _answer = _ =>
        {
            var busy = Json(HttpStatusCode.TooManyRequests, $"{{\"error\":{{\"message\":\"{EngineWords}\"}}}}");
            if (sent is not null)
            {
                busy.Headers.TryAddWithoutValidation("Retry-After", sent);
            }

            return Task.FromResult(busy);
        };

        var response = await PostAsync(TestWav.Pcm16Mono());

        await ShouldBeFailureAsync(response, HttpStatusCode.TooManyRequests, "Busy");
        response.Headers.RetryAfter?.Delta?.TotalSeconds.ToString("0").ShouldBe(expected);
        response.Headers.Contains("Retry-After").ShouldBe(expected is not null);
    }

    [Test]
    public async Task A_service_that_does_not_answer_is_502_unreachable()
    {
        await ConfigureAsync();
        _answer = _ => throw new HttpRequestException(EngineWords);

        var response = await PostAsync(TestWav.Pcm16Mono());

        await ShouldBeFailureAsync(response, HttpStatusCode.BadGateway, "Unreachable");
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.BadRequest)]
    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.ServiceUnavailable)]
    public async Task A_service_that_answers_an_error_is_502_refused_and_its_words_are_never_shown_or_logged(HttpStatusCode status)
    {
        await ConfigureAsync();
        _answer = _ => Task.FromResult(Json(status, $"{{\"error\":{{\"code\":\"x\",\"message\":\"{EngineWords}\"}}}}"));

        var response = await PostAsync(TestWav.Pcm16Mono());

        await ShouldBeFailureAsync(response, HttpStatusCode.BadGateway, "Refused");
        string.Join("\n", _factory.Logs.AllText).ShouldNotContain(EngineWords);
    }

    [TestCase(SpeechModelInstallState.Installing, "ModelsInstalling")]
    [TestCase(SpeechModelInstallState.FailedWillRetry, "ModelsInstallRetrying")]
    public async Task A_refusal_while_the_models_are_installed_is_409_with_that_kind(SpeechModelInstallState state, string kind)
    {
        await ConfigureAsync();
        _factory.SpeechModels.Set(state);
        _answer = _ => Task.FromResult(Json(
            HttpStatusCode.ServiceUnavailable, $"{{\"error\":{{\"code\":\"model_not_installed\",\"message\":\"{EngineWords}\"}}}}"));

        var response = await PostAsync(TestWav.Pcm16Mono());

        await ShouldBeFailureAsync(response, HttpStatusCode.Conflict, kind);
    }

    [TestCase("not json")]
    [TestCase("{\"text\":5}")]
    [TestCase("{}")]
    public async Task A_success_without_a_usable_text_is_502_bad_answer_and_the_body_is_never_shown(string body)
    {
        await ConfigureAsync();
        _answer = _ => Task.FromResult(Json(HttpStatusCode.OK, body + EngineWords));

        var response = await PostAsync(TestWav.Pcm16Mono());

        await ShouldBeFailureAsync(response, HttpStatusCode.BadGateway, "BadAnswer");
    }

    [Test]
    public async Task The_text_is_cleaned_of_control_characters_and_cut_to_the_limit()
    {
        await ConfigureAsync();
        var long4500 = new string('a', SpeechRules.MaxTextLength + 500);
        _answer = _ => Task.FromResult(Json(HttpStatusCode.OK, JsonSerializer.Serialize(new { text = "Hallo\u0000\u0007 Welt\r\n" + long4500 })));

        var response = await PostAsync(TestWav.Pcm16Mono());

        var text = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("text").GetString()!;
        text.Length.ShouldBe(SpeechRules.MaxTextLength);
        text.ShouldStartWith("Hallo Welt aaa");
        text.ShouldNotContain("\u0000");
    }

    [Test]
    public async Task Without_a_session_the_route_is_401_and_nothing_is_forwarded()
    {
        await ConfigureAsync();
        using var anonymous = _factory.CreateGuardedClient();

        var response = await anonymous.PostAsync($"{TranscribePath}?language=de", WavContent(TestWav.Pcm16Mono()));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_post_without_the_guard_header_is_403_and_nothing_is_forwarded()
    {
        await ConfigureAsync();
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        var response = await unguarded.PostAsync($"{TranscribePath}?language=de", WavContent(TestWav.Pcm16Mono()));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_audio_and_its_length_never_reach_a_log_or_an_answer_also_with_every_category_at_trace()
    {
        await ConfigureAsync();
        var wav = TestWav.Pcm16Mono(DistinctiveDataBytes, AudioMarker);

        var ok = await PostAsync(wav);
        _answer = _ => throw new HttpRequestException(EngineWords);
        var failed = await PostAsync(wav);
        await PostAsync(Encoding.UTF8.GetBytes(AudioMarker + new string('x', 100)));

        var entries = _factory.Logs.Entries.Where(entry => !LoggingExempt.Contains(entry.Category)).ToList();
        entries.ShouldNotBeEmpty();
        var responses = new[] { await ok.Content.ReadAsStringAsync(), await failed.Content.ReadAsStringAsync() };
        SecretLeakScan.FindLeak(
            [("audio marker", AudioMarker), ("audio bytes", Convert.ToBase64String(wav[..64]))],
            [("audio length", wav.Length.ToString()), ("audio data length", DistinctiveDataBytes.ToString())],
            responses,
            entries).ShouldBeNull();
    }

    private async Task ConfigureAsync() =>
        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private Task<HttpResponseMessage> PostAsync(byte[] body, string language = "de") =>
        _client.PostAsync($"{TranscribePath}?language={language}", WavContent(body));

    private static ByteArrayContent WavContent(byte[] body)
    {
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
        return content;
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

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
