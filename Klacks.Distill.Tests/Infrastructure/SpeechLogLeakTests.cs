// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Speech;
using Klacks.Distill.Tests.Application;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The runtime counterpart of the code guards for spoken replies: the real handler and the real client run every outcome (success,
/// busy, refused with a message, a success that is no audio, no answer, a throwing service) with markers in the spoken text, in the
/// service's error message, in its answer body and in the key, and no marker may appear in any log line, any exception text, the
/// answer body that the failure kind becomes, or the string form of the input, the command and the result.
/// </summary>
[TestFixture]
public class SpeechLogLeakTests
{
    private const string BaseUrl = "https://stt.example.org:8443/base/";
    private const string TextMarker = "spoken-text-marker-3d71";
    private const string ErrorMarker = "service-error-marker-8e05";
    private const string BodyMarker = "service-body-marker-61ab";
    private const string KeyMarker = "key-marker-c94f";
    private const string Language = "de";

    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly byte[] Audio = TestWav.Pcm16Mono();

    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp() => _logs = new LogCapture();

    [Test]
    public async Task No_outcome_leaks_the_text_the_service_words_or_the_key()
    {
        var outcomes = new List<Func<CapturedSttRequest, HttpResponseMessage>>
        {
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Audio) },
            _ => Busy(),
            _ => Json(HttpStatusCode.InternalServerError, "{\"error\":{\"message\":\"" + ErrorMarker + TextMarker + "\"}}"),
            _ => Json(HttpStatusCode.ServiceUnavailable, "{\"error\":{\"code\":\"model_not_installed\",\"message\":\"" + ErrorMarker + "\"}}"),
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(BodyMarker + TextMarker) },
            _ => throw new HttpRequestException(ErrorMarker + TextMarker + KeyMarker + BaseUrl),
            _ => throw new InvalidOperationException(ErrorMarker + TextMarker + KeyMarker),
        };
        var answerBodies = new List<string>();

        foreach (var outcome in outcomes)
        {
            var result = await SynthesizeAsync(outcome);

            answerBodies.Add(JsonSerializer.Serialize(result.Failure is { } failure ? new SpeechFailure(failure) : (object)new { ok = true }));
            result.ToString().ShouldNotContain(TextMarker);
        }

        var everything = string.Join("\n", _logs.AllText.Concat(answerBodies));
        everything.ShouldNotBeEmpty();
        foreach (var marker in new[] { TextMarker, ErrorMarker, BodyMarker, KeyMarker, "stt.example.org" })
        {
            everything.ShouldNotContain(marker);
        }

        _logs.Exceptions.ShouldBeEmpty();
        _logs.ErrorCount.ShouldBe(0);
    }

    [Test]
    public void The_input_the_command_and_the_result_never_print_the_text_or_the_audio()
    {
        var input = new SpeechSynthesisInput { Text = TextMarker, Language = Language };

        input.ToString().ShouldNotContain(TextMarker);
        new SynthesizeSpeechCommand(TextMarker, Language).ToString().ShouldNotContain(TextMarker);
        SpeechSynthesisResult.Synthesized(Encoding.ASCII.GetBytes(TextMarker)).ToString().ShouldNotContain(TextMarker);
        SpeechSynthesisResult.Failed(SpeechFailureKind.Busy, 5).ToString().ShouldNotContain(TextMarker);
        new VoiceStatus(false, SpeechFailureKind.Unreachable, true, "supertonic:F1").ToString().ShouldNotContain(TextMarker);
    }

    private async Task<SpeechSynthesisResult> SynthesizeAsync(Func<CapturedSttRequest, HttpResponseMessage> respond)
    {
        var service = new FakeLocalSttService((captured, _) => Task.FromResult(respond(captured)));
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(LocalSttContract.HttpClientName)
            .Returns(_ => new HttpClient(service, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan });
        var protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        var repository = new FakeSpeechSettingsRepository
        {
            Stored = new SpeechSetting
            {
                Id = 1, Engine = SpeechEngine.LocalStt, LocalSttUrl = BaseUrl, ProtectedApiKey = protector.Protect(KeyMarker),
            },
        };
        var client = new LocalTtsClient(factory, new CapturingLogger<LocalTtsClient>(_logs), new ManualTimeProvider(Now));
        var handler = new SynthesizeSpeechCommandHandler(repository, protector, client);

        try
        {
            return await handler.Handle(new SynthesizeSpeechCommand(TextMarker + " bleibt hier.", Language), CancellationToken.None);
        }
        catch (InvalidOperationException)
        {
            return SpeechSynthesisResult.Failed(SpeechFailureKind.Unreachable);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Busy()
    {
        var response = Json(HttpStatusCode.TooManyRequests, "{\"error\":{\"code\":\"busy\",\"message\":\"" + ErrorMarker + "\"}}");
        response.Headers.TryAddWithoutValidation("Retry-After", "5");
        return response;
    }
}
