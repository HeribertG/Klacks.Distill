// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Speech input. The settings (engine, spoken replies, voice; the address of the local speech service is configured, never sent): a
/// settings body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read, and a voice the handler
/// refuses is a 400 with the problem-details key of the field. The transcription: the recording is
/// the raw request body (<c>audio/wav</c> only, otherwise 415; a language outside <see cref="SpeechRules.Languages"/> is a 400 before
/// that), refused with 413 when it is over <see cref="SpeechRules.MaxAudioBytes"/> (before it is read when the length says so, and
/// the body is never read beyond the limit), 400 unless it passes <see cref="WavHeaderRule"/>; the answer is the text after the name
/// list (and, with the query <c>correct=true</c> of the assistant bar, after the local cleanup or the AI correction, with the text
/// before the cleanup when the cleanup changed it), or a body that
/// names the kind of failure (409, 429 with its Retry-After, 502) and never the service's own words. The audio is never stored or
/// logged. The status asks the service whether it is ready. The synthesis (<c>POST synthesize</c>, JSON <c>{ text, language }</c>, at most
/// <see cref="SpeechSynthesisRules.MaxBodyBytes"/> bytes, 415 for another content type, 413 over the limit, 400 with the field key for
/// a broken body, a language outside the four or a text over <see cref="SpeechSynthesisRules.MaxTextChars"/> characters) answers one
/// sentence as <c>audio/wav</c>, 204 when nothing speakable is left, or the kind of failure like the transcription (409 also for a
/// voice that is not installed, and for models that Distill is still installing or will try again to install). The voice status (<c>GET voice</c>) says whether the voice is ready and what the owner chose.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/speech")]
public sealed class SpeechController(IMediator mediator) : ControllerBase
{
    private static readonly JsonSerializerOptions InputJson = new(JsonSerializerDefaults.Web);

    [HttpGet("settings")]
    public Task<SpeechSettingsSummary> GetSettings(CancellationToken cancellationToken) =>
        mediator.Send(new GetSpeechSettingsQuery(), cancellationToken);

    [HttpPut("settings")]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> UpdateSettings([FromBody] SpeechSettingsInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateSpeechSettingsCommand(input), cancellationToken);
        return result switch
        {
            UpdateSpeechSettingsResult.Updated => NoContent(),
            _ => Refused(nameof(SpeechSettingsInput.ReplyVoice), SpeechErrorTexts.ReplyVoiceNotAllowed),
        };
    }

    [HttpPost("transcribe")]
    [RequestSizeLimit(SpeechRules.MaxAudioBytes)]
    [NoFormValueProviders]
    public async Task<IActionResult> Transcribe(CancellationToken cancellationToken)
    {
        var query = new SpeechTranscribeQuery { Language = Request.Query[SpeechRules.LanguageQueryKey].ToString() };
        if (!TryValidateModel(query))
        {
            return ValidationProblem(ModelState);
        }

        if (!IsWavContentType(Request.ContentType))
        {
            return StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        if (Request.ContentLength > SpeechRules.MaxAudioBytes)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var wav = await BoundedBodyReader.ReadAsync(Request.Body, SpeechRules.MaxAudioBytes, cancellationToken);
        if (wav is null)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        if (!WavHeaderRule.IsPcmMono16Bit(wav))
        {
            return BadRequest();
        }

        var correct = bool.TryParse(Request.Query[SpeechRules.CorrectQueryKey].ToString(), out var asked) && asked;
        var result = await mediator.Send(new TranscribeSpeechCommand(wav, query.Language, correct), cancellationToken);
        return Answer(result);
    }

    [HttpGet("status")]
    public Task<SpeechStatus> GetStatus(CancellationToken cancellationToken) =>
        mediator.Send(new GetSpeechStatusQuery(), cancellationToken);

    [HttpPost("synthesize")]
    [RequestSizeLimit(SpeechSynthesisRules.MaxBodyBytes)]
    [NoFormValueProviders]
    public async Task<IActionResult> Synthesize(CancellationToken cancellationToken)
    {
        if (!IsJsonContentType(Request.ContentType))
        {
            return StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        if (Request.ContentLength > SpeechSynthesisRules.MaxBodyBytes)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var body = await BoundedBodyReader.ReadAsync(Request.Body, SpeechSynthesisRules.MaxBodyBytes, cancellationToken);
        if (body is null)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var input = ReadInput(body);
        if (input is null)
        {
            return Refused(SpeechErrorTexts.BodyKey, SpeechErrorTexts.BodyNotValid);
        }

        if (!TryValidateModel(input))
        {
            return ValidationProblem(ModelState);
        }

        var result = await mediator.Send(new SynthesizeSpeechCommand(input.Text, input.Language), cancellationToken);
        if (result.TextTooLong)
        {
            return Refused(SpeechErrorTexts.TextKey, SpeechErrorTexts.TextTooLong);
        }

        if (result.Failure is { } failure)
        {
            return Failure(failure, result.RetryAfterSeconds);
        }

        return result.Wav is { } wav ? File(wav, SpeechRules.WavMediaType) : NoContent();
    }

    [HttpGet("voice")]
    public Task<VoiceStatus> GetVoiceStatus(CancellationToken cancellationToken) =>
        mediator.Send(new GetVoiceStatusQuery(), cancellationToken);

    private static bool IsJsonContentType(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var parsed)
        && string.Equals(parsed.MediaType.Value, System.Net.Mime.MediaTypeNames.Application.Json, StringComparison.OrdinalIgnoreCase);

    private static SpeechSynthesisInput? ReadInput(byte[] body)
    {
        try
        {
            return JsonSerializer.Deserialize<SpeechSynthesisInput>(body, InputJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsWavContentType(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var parsed)
        && string.Equals(parsed.MediaType.Value, SpeechRules.WavMediaType, StringComparison.OrdinalIgnoreCase);

    private IActionResult Answer(SpeechTranscriptionResult result)
    {
        if (result.Failure is not { } failure)
        {
            return Ok(new SpeechTranscription(result.Text ?? string.Empty, result.BeforeCleanup));
        }

        return Failure(failure, result.RetryAfterSeconds);
    }

    private IActionResult Failure(SpeechFailureKind failure, int? retryAfterSeconds)
    {
        var body = new SpeechFailure(failure);
        switch (failure)
        {
            case SpeechFailureKind.NotConfigured:
            case SpeechFailureKind.VoiceNotInstalled:
            case SpeechFailureKind.ModelsInstalling:
            case SpeechFailureKind.ModelsInstallRetrying:
                return Conflict(body);
            case SpeechFailureKind.Busy:
                if (retryAfterSeconds is { } seconds)
                {
                    Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                }

                return StatusCode(StatusCodes.Status429TooManyRequests, body);
            default:
                return StatusCode(StatusCodes.Status502BadGateway, body);
        }
    }

    private IActionResult Refused(string key, string text)
    {
        ModelState.AddModelError(key, text);
        return ValidationProblem(ModelState);
    }
}
