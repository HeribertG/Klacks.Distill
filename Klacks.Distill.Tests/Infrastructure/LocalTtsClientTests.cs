// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Speech;
using Klacks.Distill.Tests.Application;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The client of the voice of the local speech service: what it sends (JSON with input, voice and language to the speech route, a
/// bearer only with a key, no Origin, no cookie), how it reads the answer (a WAV within the size cap; busy with a capped Retry-After;
/// voice not installed on 503 with that code; refused for any other error status and for a redirect; bad answer for a success that is
/// no WAV or too big; unreachable for no answer and for a call that takes too long), that a cancelled caller is not reported as a
/// failure of the service, that nothing of the text or of the service's own words reaches a log, and the models check.
/// </summary>
[TestFixture]
public class LocalTtsClientTests
{
    private const string BaseUrl = "https://stt.example.org:8443/base/";
    private const string ApiKey = "tts-client-test-key-4e8a";
    private const string Voice = "supertonic:F1";
    private const string Language = "de";
    private const string SpokenText = "Der Marker spoken-marker-77 wird nie geloggt.";
    private const string EngineWords = "engine-words-never-shown";
    private const int AbsurdRetryAfterSeconds = 1_000_000;
    private const int CappedRetryAfterSeconds = 3600;
    private const int CdSampleRate = 44100;
    private const int WavDataBytes = 1000;

    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly string[] BrowserHeaders = ["Origin", "Cookie", "Referer", "X-Distill-Request"];

    private ManualTimeProvider _time = null!;
    private LogCapture _logs = null!;
    private byte[] _wav = null!;

    [SetUp]
    public void SetUp()
    {
        _time = new ManualTimeProvider(Now);
        _logs = new LogCapture();
        _wav = TestWav.Build(TestWav.PcmFormat, 1, CdSampleRate, 16, WavDataBytes);
    }

    [Test]
    public async Task The_request_has_json_with_input_voice_language_and_no_origin_and_no_cookie()
    {
        var service = Service(_ => Wav(_wav));

        var result = await ClientFor(service).SynthesizeAsync(BaseUrl, ApiKey, SpokenText, Voice, Language, CancellationToken.None);

        result.Wav.ShouldBe(_wav);
        var request = service.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Post);
        request.Uri.ShouldBe(new Uri("https://stt.example.org:8443/base/v1/audio/speech"));
        request.ContentType.ShouldStartWith("application/json");
        using var body = JsonDocument.Parse(request.Body!);
        body.RootElement.EnumerateObject().Select(property => property.Name).ShouldBe(["input", "voice", "language"], ignoreOrder: true);
        body.RootElement.GetProperty("input").GetString().ShouldBe(SpokenText);
        body.RootElement.GetProperty("voice").GetString().ShouldBe(Voice);
        body.RootElement.GetProperty("language").GetString().ShouldBe(Language);
        foreach (var name in BrowserHeaders)
        {
            request.HeaderNames.ShouldNotContain(name, StringComparer.OrdinalIgnoreCase);
        }

        request.Authorization.ShouldBe($"Bearer {ApiKey}");
    }

    [Test]
    public async Task Without_a_key_no_authorization_header()
    {
        var service = Service(_ => Wav(_wav));

        await ClientFor(service).SynthesizeAsync(BaseUrl, null, SpokenText, Voice, Language, CancellationToken.None);

        service.Requests.Single().Authorization.ShouldBeNull();
        service.Requests.Single().HeaderNames.ShouldNotContain("Authorization", StringComparer.OrdinalIgnoreCase);
    }

    [Test]
    public async Task A_wav_answer_is_returned_also_at_the_rate_of_the_model()
    {
        var service = Service(_ => Wav(_wav));

        var result = await ClientFor(service).SynthesizeAsync(BaseUrl, null, SpokenText, Voice, Language, CancellationToken.None);

        result.Failure.ShouldBeNull();
        result.Wav.ShouldBe(_wav);
    }

    [TestCase("5", 5)]
    [TestCase("0", 0)]
    [TestCase("1000000", CappedRetryAfterSeconds)]
    public async Task Busy_gives_busy_and_the_retry_after_capped(string header, int expected)
    {
        var service = Service(_ => Busy(header));

        var result = await ClientFor(service).SynthesizeAsync(BaseUrl, null, SpokenText, Voice, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.Busy);
        result.RetryAfterSeconds.ShouldBe(expected);
        result.Wav.ShouldBeNull();
        AbsurdRetryAfterSeconds.ShouldBeGreaterThan(CappedRetryAfterSeconds);
    }

    [Test]
    public async Task Model_not_installed_gives_voice_not_installed()
    {
        var service = Service(_ => Json(HttpStatusCode.ServiceUnavailable, "{\"error\":{\"code\":\"model_not_installed\",\"message\":\"x\"}}"));

        var result = await ClientFor(service).SynthesizeAsync(BaseUrl, null, SpokenText, Voice, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.VoiceNotInstalled);
    }

    [TestCase(HttpStatusCode.ServiceUnavailable, "{\"error\":{\"code\":\"other\"}}")]
    [TestCase(HttpStatusCode.ServiceUnavailable, "not json")]
    [TestCase(HttpStatusCode.BadRequest, "{\"error\":{\"code\":\"unknown_voice\"}}")]
    [TestCase(HttpStatusCode.RequestEntityTooLarge, "{\"error\":{\"code\":\"text_too_long\"}}")]
    [TestCase(HttpStatusCode.Unauthorized, "")]
    [TestCase(HttpStatusCode.InternalServerError, "{\"error\":{\"code\":\"synthesis_failed\",\"message\":\"engine-words-never-shown\"}}")]
    public async Task Other_errors_give_refused_and_the_body_is_never_in_the_result(HttpStatusCode status, string body)
    {
        var service = Service(_ => Json(status, body));

        var result = await ClientFor(service).SynthesizeAsync(BaseUrl, null, SpokenText, Voice, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.Refused);
        result.ToString().ShouldNotContain(EngineWords);
    }

    [Test]
    public async Task A_not_installed_marker_beyond_the_error_body_cap_is_only_refused()
    {
        var padded = "{\"pad\":\"" + new string('a', 2000) + "\",\"error\":{\"code\":\"model_not_installed\"}}";
        var service = Service(_ => Json(HttpStatusCode.ServiceUnavailable, padded));

        var result = await ClientFor(service).SynthesizeAsync(BaseUrl, null, SpokenText, Voice, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.Refused);
    }

    [Test]
    public async Task A_redirect_is_not_followed()
    {
        var service = Service(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Redirect);
            response.Headers.Location = new Uri("https://elsewhere.example.org/v1/audio/speech");
            return response;
        });

        var result = await ClientFor(service).SynthesizeAsync(BaseUrl, ApiKey, SpokenText, Voice, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.Refused);
        service.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task An_answer_over_the_cap_is_a_bad_answer_read_no_further()
    {
        var read = new CountingEndlessStream();
        var service = Service(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(read) });

        var result = await ClientFor(service).SynthesizeAsync(BaseUrl, null, SpokenText, Voice, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.BadAnswer);
        read.BytesRead.ShouldBeLessThan(SpeechSynthesisRules.MaxAudioBytes + CountingEndlessStream.ReadAheadAllowanceBytes);
    }

    [TestCase("")]
    [TestCase("{\"text\":\"a\"}")]
    [TestCase("RIFF")]
    public async Task A_success_that_is_no_wav_is_a_bad_answer(string body)
    {
        var service = Service(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes(body)) });

        var result = await ClientFor(service).SynthesizeAsync(BaseUrl, null, SpokenText, Voice, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.BadAnswer);
    }

    [Test]
    public async Task A_wav_with_two_channels_is_a_bad_answer()
    {
        var stereo = TestWav.Build(TestWav.PcmFormat, 2, CdSampleRate, 16, WavDataBytes);
        var service = Service(_ => Wav(stereo));

        var result = await ClientFor(service).SynthesizeAsync(BaseUrl, null, SpokenText, Voice, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.BadAnswer);
    }

    [Test]
    public async Task No_answer_gives_unreachable()
    {
        var service = Service(_ => throw new HttpRequestException(EngineWords));

        var result = await ClientFor(service).SynthesizeAsync(BaseUrl, null, SpokenText, Voice, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.Unreachable);
    }

    [Test]
    public async Task The_timeout_gives_unreachable()
    {
        var service = new FakeLocalSttService(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var client = ClientFor(service);
        var timerCreated = _time.NextTimerCreated();

        var call = client.SynthesizeAsync(BaseUrl, null, SpokenText, Voice, Language, CancellationToken.None);
        await timerCreated.WaitAsync(TimeSpan.FromSeconds(10));
        _time.Advance(TimeSpan.FromSeconds(SpeechSynthesisRules.SynthesizeTimeoutSeconds - 1));
        call.IsCompleted.ShouldBeFalse();
        _time.Advance(TimeSpan.FromSeconds(1));
        var result = await call.WaitAsync(TimeSpan.FromSeconds(10));

        result.Failure.ShouldBe(SpeechFailureKind.Unreachable);
    }

    [Test]
    public async Task A_caller_cancel_stays_a_cancel()
    {
        using var cancel = new CancellationTokenSource();
        var service = new FakeLocalSttService(async (_, token) =>
        {
            await cancel.CancelAsync();
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        await Should.ThrowAsync<OperationCanceledException>(
            () => ClientFor(service).SynthesizeAsync(BaseUrl, null, SpokenText, Voice, Language, cancel.Token));
    }

    [Test]
    public async Task Nothing_is_logged_but_the_kind_or_type()
    {
        var failing = Service(_ => throw new HttpRequestException(EngineWords + BaseUrl + ApiKey + SpokenText));
        var refusing = Service(_ => Json(HttpStatusCode.InternalServerError, "{\"error\":{\"message\":\"" + EngineWords + SpokenText + "\"}}"));
        var badAnswer = Service(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(EngineWords + SpokenText) });

        await ClientFor(failing).SynthesizeAsync(BaseUrl, ApiKey, SpokenText, Voice, Language, CancellationToken.None);
        await ClientFor(refusing).SynthesizeAsync(BaseUrl, ApiKey, SpokenText, Voice, Language, CancellationToken.None);
        await ClientFor(badAnswer).SynthesizeAsync(BaseUrl, ApiKey, SpokenText, Voice, Language, CancellationToken.None);
        await ClientFor(Service(_ => Wav(_wav))).SynthesizeAsync(BaseUrl, ApiKey, SpokenText, Voice, Language, CancellationToken.None);

        var text = string.Join("\n", _logs.AllText);
        text.ShouldNotBeEmpty();
        foreach (var forbidden in new[] { EngineWords, ApiKey, "stt.example.org", "spoken-marker-77", "Marker" })
        {
            text.ShouldNotContain(forbidden);
        }

        _logs.Exceptions.ShouldBeEmpty();
    }

    [Test]
    public async Task The_models_list_with_the_voice_is_ready_and_without_it_is_voice_not_installed()
    {
        var with = Service(_ => Json(HttpStatusCode.OK, "{\"object\":\"list\",\"data\":[{\"id\":\"parakeet\"},{\"id\":\"supertonic-3-int8\"}]}"));
        var without = Service(_ => Json(HttpStatusCode.OK, "{\"data\":[{\"id\":\"parakeet\"}]}"));
        var empty = Service(_ => Json(HttpStatusCode.OK, "{\"data\":[]}"));

        (await ClientFor(with).CheckVoiceInstalledAsync(BaseUrl, ApiKey, CancellationToken.None)).ShouldBeNull();
        (await ClientFor(without).CheckVoiceInstalledAsync(BaseUrl, null, CancellationToken.None)).ShouldBe(SpeechFailureKind.VoiceNotInstalled);
        (await ClientFor(empty).CheckVoiceInstalledAsync(BaseUrl, null, CancellationToken.None)).ShouldBe(SpeechFailureKind.VoiceNotInstalled);
        with.Requests.Single().Method.ShouldBe(HttpMethod.Get);
        with.Requests.Single().Uri.ShouldBe(new Uri("https://stt.example.org:8443/base/v1/models"));
        with.Requests.Single().Authorization.ShouldBe($"Bearer {ApiKey}");
        without.Requests.Single().Authorization.ShouldBeNull();
    }

    [TestCase(HttpStatusCode.Unauthorized, SpeechFailureKind.Refused)]
    [TestCase(HttpStatusCode.InternalServerError, SpeechFailureKind.Refused)]
    [TestCase(HttpStatusCode.Redirect, SpeechFailureKind.Refused)]
    public async Task A_models_error_status_is_refused(HttpStatusCode status, SpeechFailureKind expected)
    {
        var service = Service(_ => new HttpResponseMessage(status));

        (await ClientFor(service).CheckVoiceInstalledAsync(BaseUrl, null, CancellationToken.None)).ShouldBe(expected);
    }

    [TestCase("")]
    [TestCase("not json")]
    [TestCase("[]")]
    [TestCase("{\"data\":5}")]
    [TestCase("{\"data\":[5]}")]
    [TestCase("{\"other\":[]}")]
    public async Task A_models_answer_without_a_usable_list_is_a_bad_answer(string body)
    {
        var service = Service(_ => Json(HttpStatusCode.OK, body));

        (await ClientFor(service).CheckVoiceInstalledAsync(BaseUrl, null, CancellationToken.None)).ShouldBe(SpeechFailureKind.BadAnswer);
    }

    [Test]
    public async Task A_models_answer_over_the_cap_is_a_bad_answer()
    {
        var padded = "{\"data\":[{\"id\":\"supertonic-3-int8\"}]}" + new string(' ', SpeechSynthesisRules.MaxModelsAnswerBytes);
        var service = Service(_ => Json(HttpStatusCode.OK, padded));

        (await ClientFor(service).CheckVoiceInstalledAsync(BaseUrl, null, CancellationToken.None)).ShouldBe(SpeechFailureKind.BadAnswer);
    }

    [Test]
    public async Task No_models_answer_is_unreachable_and_logs_no_exception_text()
    {
        var failing = Service(_ => throw new HttpRequestException(EngineWords));

        (await ClientFor(failing).CheckVoiceInstalledAsync(BaseUrl, null, CancellationToken.None)).ShouldBe(SpeechFailureKind.Unreachable);

        string.Join(Environment.NewLine, _logs.AllText).ShouldNotContain(EngineWords);
    }

    [Test]
    public async Task The_models_check_gives_up_after_five_seconds()
    {
        var hanging = new FakeLocalSttService(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var client = ClientFor(hanging);
        var timerCreated = _time.NextTimerCreated();

        var call = client.CheckVoiceInstalledAsync(BaseUrl, null, CancellationToken.None);
        await timerCreated.WaitAsync(TimeSpan.FromSeconds(10));
        _time.Advance(TimeSpan.FromSeconds(SpeechSynthesisRules.ModelsTimeoutSeconds - 1));
        call.IsCompleted.ShouldBeFalse();
        _time.Advance(TimeSpan.FromSeconds(1));

        (await call.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBe(SpeechFailureKind.Unreachable);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Wav(byte[] wav) =>
        new(HttpStatusCode.OK) { Content = new ByteArrayContent(wav) };

    private static HttpResponseMessage Busy(string retryAfter)
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent("{\"error\":{\"code\":\"busy\"}}", Encoding.UTF8, "application/json"),
        };
        response.Headers.TryAddWithoutValidation("Retry-After", retryAfter);
        return response;
    }

    private FakeLocalSttService Service(Func<CapturedSttRequest, HttpResponseMessage> respond) =>
        new((captured, _) => Task.FromResult(respond(captured)));

    private LocalTtsClient ClientFor(FakeLocalSttService service)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(LocalSttContract.HttpClientName)
            .Returns(_ => new HttpClient(service, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan });
        return new LocalTtsClient(factory, new CapturingLogger<LocalTtsClient>(_logs), _time);
    }

    private sealed class CountingEndlessStream : Stream
    {
        internal const int ReadAheadAllowanceBytes = 256 * 1024;

        internal long BytesRead { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            Array.Fill(buffer, (byte)' ', offset, count);
            BytesRead += count;
            return count;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            buffer.Span.Fill((byte)' ');
            BytesRead += buffer.Length;
            return ValueTask.FromResult(buffer.Length);
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
