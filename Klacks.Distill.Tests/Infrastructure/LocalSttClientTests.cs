// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Speech;
using Klacks.Distill.Tests.Application;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The client of the local speech service: what it sends (route, multipart fields, bearer only with a key, no Origin and no other
/// browser header), how it reads the answer (text of a success within the size cap; busy with a capped Retry-After; refused for any
/// error status; bad answer for a success without a usable text; unreachable for no answer and for a call that takes too long), that a
/// cancelled caller is not reported as a failure of the service, and that a failure is logged by its kind only.
/// </summary>
[TestFixture]
public class LocalSttClientTests
{
    private const string BaseUrl = "https://stt.example.org:8443/base/";
    private const string ApiKey = "stt-client-test-key-9d2f";
    private const string Language = "fr";
    private const string Heard = "bonjour tout le monde";
    private const string EngineWords = "engine-words-never-shown";
    private const int AbsurdRetryAfterSeconds = 1_000_000;
    private const int CappedRetryAfterSeconds = 3600;
    private const int RetryAfterSeconds = 5;

    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly string[] BrowserHeaders = ["Origin", "Cookie", "Referer"];

    private ManualTimeProvider _time = null!;
    private LogCapture _logs = null!;
    private byte[] _wav = null!;

    [SetUp]
    public void SetUp()
    {
        _time = new ManualTimeProvider(Now);
        _logs = new LogCapture();
        _wav = TestWav.Pcm16Mono(marker: "wav-marker-5d");
    }

    [Test]
    public async Task The_audio_goes_as_multipart_to_the_transcriptions_route_below_the_address_with_the_file_and_the_language_only()
    {
        var service = Service(_ => Json(HttpStatusCode.OK, $"{{\"text\":\"{Heard}\"}}"));

        var result = await ClientFor(service).TranscribeAsync(BaseUrl, null, _wav, Language, CancellationToken.None);

        result.Text.ShouldBe(Heard);
        result.Failure.ShouldBeNull();
        var request = service.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Post);
        request.Uri.ShouldBe(new Uri("https://stt.example.org:8443/base/v1/audio/transcriptions"));
        request.ContentType.ShouldStartWith("multipart/form-data; boundary=");
        request.Parts.Select(part => part.Name).ShouldBe(["file", "language"]);
        var file = request.Parts[0];
        file.FileName.ShouldBe("audio.wav");
        file.ContentType.ShouldBe("audio/wav");
        file.Bytes.ShouldBe(_wav);
        Encoding.UTF8.GetString(request.Parts[1].Bytes).ShouldBe(Language);
        request.Parts[1].FileName.ShouldBeNull();
    }

    [Test]
    public async Task A_key_is_sent_as_a_bearer_token()
    {
        var service = Service(_ => Json(HttpStatusCode.OK, "{\"text\":\"a\"}"));

        await ClientFor(service).TranscribeAsync(BaseUrl, ApiKey, _wav, Language, CancellationToken.None);

        service.Requests.Single().Authorization.ShouldBe($"Bearer {ApiKey}");
    }

    [Test]
    public async Task Without_a_key_no_authorization_header_is_sent()
    {
        var service = Service(_ => Json(HttpStatusCode.OK, "{\"text\":\"a\"}"));

        await ClientFor(service).TranscribeAsync(BaseUrl, null, _wav, Language, CancellationToken.None);

        service.Requests.Single().Authorization.ShouldBeNull();
        service.Requests.Single().HeaderNames.ShouldNotContain("Authorization", StringComparer.OrdinalIgnoreCase);
    }

    [Test]
    public async Task No_browser_header_is_sent_because_the_service_refuses_a_request_that_carries_an_origin()
    {
        var service = Service(_ => Json(HttpStatusCode.OK, "{\"text\":\"a\"}"));

        await ClientFor(service).TranscribeAsync(BaseUrl, ApiKey, _wav, Language, CancellationToken.None);

        foreach (var name in BrowserHeaders)
        {
            service.Requests.Single().HeaderNames.ShouldNotContain(name, StringComparer.OrdinalIgnoreCase);
        }
    }

    [TestCase("{\"text\":\"a\",\"language\":\"fr\",\"duration\":1.5}")]
    [TestCase("  {\"text\":\"a\"}  ")]
    [TestCase("﻿{\"text\":\"a\"}")]
    public async Task A_success_with_a_text_property_is_read_and_other_properties_are_ignored(string body)
    {
        var service = Service(_ => Json(HttpStatusCode.OK, body));

        var result = await ClientFor(service).TranscribeAsync(BaseUrl, null, _wav, Language, CancellationToken.None);

        result.Text.ShouldBe("a");
    }

    [Test]
    public async Task An_empty_text_is_a_success()
    {
        var service = Service(_ => Json(HttpStatusCode.OK, "{\"text\":\"\"}"));

        var result = await ClientFor(service).TranscribeAsync(BaseUrl, null, _wav, Language, CancellationToken.None);

        result.Failure.ShouldBeNull();
        result.Text.ShouldBe(string.Empty);
    }

    [TestCase("")]
    [TestCase("not json")]
    [TestCase("<html>engine-words-never-shown</html>")]
    [TestCase("[]")]
    [TestCase("\"text\"")]
    [TestCase("{}")]
    [TestCase("{\"text\":5}")]
    [TestCase("{\"text\":null}")]
    [TestCase("{\"text\":[\"a\"]}")]
    [TestCase("{\"txt\":\"a\"}")]
    [TestCase("{\"text\":\"a\"")]
    public async Task A_success_without_a_usable_text_is_a_bad_answer(string body)
    {
        var service = Service(_ => Json(HttpStatusCode.OK, body));

        var result = await ClientFor(service).TranscribeAsync(BaseUrl, null, _wav, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.BadAnswer);
        result.Text.ShouldBeNull();
    }

    [Test]
    public async Task An_answer_of_exactly_the_size_cap_is_read_and_one_byte_more_is_a_bad_answer()
    {
        var atCap = Service(_ => Json(HttpStatusCode.OK, PaddedAnswer(SpeechRules.MaxServiceAnswerBytes)));
        var overCap = Service(_ => Json(HttpStatusCode.OK, PaddedAnswer(SpeechRules.MaxServiceAnswerBytes + 1)));

        var accepted = await ClientFor(atCap).TranscribeAsync(BaseUrl, null, _wav, Language, CancellationToken.None);
        var refused = await ClientFor(overCap).TranscribeAsync(BaseUrl, null, _wav, Language, CancellationToken.None);

        accepted.Text.ShouldBe("a");
        refused.Failure.ShouldBe(SpeechFailureKind.BadAnswer);
    }

    [Test]
    public async Task An_answer_without_an_end_is_cut_off_at_the_cap_and_is_a_bad_answer()
    {
        var read = new CountingEndlessStream();
        var service = Service(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(read) });

        var result = await ClientFor(service).TranscribeAsync(BaseUrl, null, _wav, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.BadAnswer);
        read.BytesRead.ShouldBeLessThan(SpeechRules.MaxServiceAnswerBytes + CountingEndlessStream.ReadAheadAllowanceBytes);
    }

    [TestCase("5", RetryAfterSeconds)]
    [TestCase("0", 0)]
    [TestCase("1000000", CappedRetryAfterSeconds)]
    [TestCase("3600", CappedRetryAfterSeconds)]
    public async Task A_busy_service_is_busy_with_its_retry_after_in_seconds_capped_at_an_hour(string header, int expected)
    {
        var service = Service(_ => Busy(header));

        var result = await ClientFor(service).TranscribeAsync(BaseUrl, null, _wav, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.Busy);
        result.RetryAfterSeconds.ShouldBe(expected);
    }

    [TestCase(null)]
    [TestCase("soon")]
    [TestCase("Wed, 21 Oct 2026 07:28:00 GMT")]
    [TestCase("-5")]
    public async Task A_busy_service_without_a_usable_retry_after_in_seconds_is_busy_without_one(string? header)
    {
        var service = Service(_ => Busy(header));

        var result = await ClientFor(service).TranscribeAsync(BaseUrl, null, _wav, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.Busy);
        result.RetryAfterSeconds.ShouldBeNull();
    }

    [TestCase(HttpStatusCode.BadRequest)]
    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.RequestEntityTooLarge)]
    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.BadGateway)]
    [TestCase(HttpStatusCode.ServiceUnavailable)]
    [TestCase(HttpStatusCode.Found)]
    [TestCase(HttpStatusCode.MovedPermanently)]
    public async Task Any_other_error_status_is_refused_and_the_words_of_the_service_are_never_returned(HttpStatusCode status)
    {
        var service = Service(_ => Json(status, $"{{\"error\":{{\"code\":\"x\",\"message\":\"{EngineWords}\"}}}}"));

        var result = await ClientFor(service).TranscribeAsync(BaseUrl, null, _wav, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.Refused);
        result.Text.ShouldBeNull();
        result.ToString().ShouldNotContain(EngineWords);
        string.Join("\n", _logs.AllText).ShouldNotContain(EngineWords);
    }

    [TestCase(typeof(HttpRequestException))]
    [TestCase(typeof(IOException))]
    [TestCase(typeof(TaskCanceledException))]
    public async Task No_answer_at_all_is_unreachable(Type exceptionType)
    {
        var service = Service(_ => throw (Exception)Activator.CreateInstance(exceptionType, EngineWords)!);

        var result = await ClientFor(service).TranscribeAsync(BaseUrl, ApiKey, _wav, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.Unreachable);
    }

    [Test]
    public async Task An_answer_that_breaks_off_while_it_is_read_is_unreachable()
    {
        var service = Service(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BreakingStream()) });

        var result = await ClientFor(service).TranscribeAsync(BaseUrl, null, _wav, Language, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.Unreachable);
    }

    [Test]
    public async Task A_call_that_takes_longer_than_thirty_seconds_is_unreachable()
    {
        var service = new FakeLocalSttService(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var client = ClientFor(service);
        var timerCreated = _time.NextTimerCreated();

        var call = client.TranscribeAsync(BaseUrl, null, _wav, Language, CancellationToken.None);
        await timerCreated.WaitAsync(TimeSpan.FromSeconds(10));
        _time.Advance(TimeSpan.FromSeconds(SpeechRules.TranscribeTimeoutSeconds - 1));
        call.IsCompleted.ShouldBeFalse();
        _time.Advance(TimeSpan.FromSeconds(1));
        var result = await call.WaitAsync(TimeSpan.FromSeconds(10));

        result.Failure.ShouldBe(SpeechFailureKind.Unreachable);
    }

    [Test]
    public async Task A_caller_that_gives_up_is_not_reported_as_a_failure_of_the_service()
    {
        using var cancel = new CancellationTokenSource();
        var service = new FakeLocalSttService(async (_, token) =>
        {
            await cancel.CancelAsync();
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        await Should.ThrowAsync<OperationCanceledException>(
            () => ClientFor(service).TranscribeAsync(BaseUrl, null, _wav, Language, cancel.Token));
    }

    [Test]
    public async Task A_failure_is_logged_by_its_kind_only_never_the_key_the_address_the_audio_or_the_exception_text()
    {
        var service = Service(_ => throw new HttpRequestException(EngineWords + BaseUrl + ApiKey));

        await ClientFor(service).TranscribeAsync(BaseUrl, ApiKey, _wav, Language, CancellationToken.None);

        var text = string.Join("\n", _logs.AllText);
        text.ShouldNotBeEmpty();
        text.ShouldNotContain(EngineWords);
        text.ShouldNotContain(ApiKey);
        text.ShouldNotContain("stt.example.org");
        text.ShouldNotContain("wav-marker-5d");
        _logs.Exceptions.ShouldBeEmpty();
    }

    [Test]
    public async Task A_success_logs_nothing()
    {
        var service = Service(_ => Json(HttpStatusCode.OK, $"{{\"text\":\"{Heard}\"}}"));

        await ClientFor(service).TranscribeAsync(BaseUrl, ApiKey, _wav, Language, CancellationToken.None);

        _logs.Entries.ShouldBeEmpty();
    }

    [Test]
    public async Task The_health_route_below_the_address_is_asked_with_a_get_and_no_key_and_no_browser_header()
    {
        var service = Service(_ => new HttpResponseMessage(HttpStatusCode.OK));

        var result = await ClientFor(service).CheckHealthAsync(BaseUrl, CancellationToken.None);

        result.ShouldBeNull();
        var request = service.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Get);
        request.Uri.ShouldBe(new Uri("https://stt.example.org:8443/base/health"));
        request.Authorization.ShouldBeNull();
        request.ContentType.ShouldBeNull();
        foreach (var name in BrowserHeaders.Append("Authorization"))
        {
            request.HeaderNames.ShouldNotContain(name, StringComparer.OrdinalIgnoreCase);
        }
    }

    [TestCase(HttpStatusCode.OK)]
    [TestCase(HttpStatusCode.NoContent)]
    public async Task Any_success_status_is_ready_and_the_body_is_never_read(HttpStatusCode status)
    {
        var service = Service(_ => new HttpResponseMessage(status) { Content = new BreakingContent() });

        var result = await ClientFor(service).CheckHealthAsync(BaseUrl, CancellationToken.None);

        result.ShouldBeNull();
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.ServiceUnavailable)]
    [TestCase(HttpStatusCode.Found)]
    public async Task Any_other_status_of_the_health_route_is_refused(HttpStatusCode status)
    {
        var service = Service(_ => new HttpResponseMessage(status));

        var result = await ClientFor(service).CheckHealthAsync(BaseUrl, CancellationToken.None);

        result.ShouldBe(SpeechFailureKind.Refused);
    }

    [TestCase(typeof(HttpRequestException))]
    [TestCase(typeof(TaskCanceledException))]
    public async Task No_answer_to_the_health_check_is_unreachable_and_logged_by_its_kind_only(Type exceptionType)
    {
        var service = Service(_ => throw (Exception)Activator.CreateInstance(exceptionType, EngineWords)!);

        var result = await ClientFor(service).CheckHealthAsync(BaseUrl, CancellationToken.None);

        result.ShouldBe(SpeechFailureKind.Unreachable);
        var text = string.Join("\n", _logs.AllText);
        text.ShouldNotBeEmpty();
        text.ShouldNotContain(EngineWords);
        text.ShouldNotContain("stt.example.org");
    }

    [Test]
    public async Task A_health_check_that_takes_longer_than_five_seconds_is_unreachable()
    {
        var service = new FakeLocalSttService(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var client = ClientFor(service);
        var timerCreated = _time.NextTimerCreated();

        var call = client.CheckHealthAsync(BaseUrl, CancellationToken.None);
        await timerCreated.WaitAsync(TimeSpan.FromSeconds(10));
        _time.Advance(TimeSpan.FromSeconds(SpeechRules.HealthTimeoutSeconds - 1));
        call.IsCompleted.ShouldBeFalse();
        _time.Advance(TimeSpan.FromSeconds(1));
        var result = await call.WaitAsync(TimeSpan.FromSeconds(10));

        result.ShouldBe(SpeechFailureKind.Unreachable);
    }

    [Test]
    public async Task A_caller_that_gives_up_during_the_health_check_is_not_reported_as_unreachable()
    {
        using var cancel = new CancellationTokenSource();
        var service = new FakeLocalSttService(async (_, token) =>
        {
            await cancel.CancelAsync();
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        await Should.ThrowAsync<OperationCanceledException>(() => ClientFor(service).CheckHealthAsync(BaseUrl, cancel.Token));
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Busy(string? retryAfter)
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent("{\"error\":{\"code\":\"busy\"}}", Encoding.UTF8, "application/json"),
        };
        if (retryAfter is not null)
        {
            response.Headers.TryAddWithoutValidation("Retry-After", retryAfter);
        }

        return response;
    }

    private static string PaddedAnswer(int totalBytes)
    {
        const string Answer = "{\"text\":\"a\"}";
        return Answer + new string(' ', totalBytes - Answer.Length);
    }

    private FakeLocalSttService Service(Func<CapturedSttRequest, HttpResponseMessage> respond) =>
        new((captured, _) => Task.FromResult(respond(captured)));

    private LocalSttClient ClientFor(FakeLocalSttService service)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(LocalSttContract.HttpClientName)
            .Returns(_ => new HttpClient(service, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan });
        return new LocalSttClient(factory, new CapturingLogger<LocalSttClient>(_logs), _time);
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

    private sealed class BreakingStream : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new IOException(EngineWords);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new IOException(EngineWords);

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class BreakingContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => throw new IOException(EngineWords);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
