// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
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
/// Speech input. The settings (engine, address and key of the local speech service): the key is accepted and never returned, a
/// settings body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read, and a refusal the handler
/// decides (address not allowed or missing) is a 400 with the problem-details key of the field. The transcription: the recording is
/// the raw request body (<c>audio/wav</c> only, otherwise 415; a language outside <see cref="SpeechRules.Languages"/> is a 400 before
/// that), refused with 413 when it is over <see cref="SpeechRules.MaxAudioBytes"/> (before it is read when the length says so, and
/// the body is never read beyond the limit), 400 unless it passes <see cref="WavHeaderRule"/>; the answer is the text, or a body that
/// names the kind of failure (409, 429 with its Retry-After, 502) and never the service's own words. The audio is never stored or
/// logged. The status asks the service whether it is ready.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/speech")]
public sealed class SpeechController(IMediator mediator) : ControllerBase
{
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
            UpdateSpeechSettingsResult.AddressRequired => Refused(nameof(SpeechSettingsInput.LocalSttUrl), SpeechErrorTexts.AddressRequired),
            UpdateSpeechSettingsResult.ReplyVoiceNotAllowed => Refused(nameof(SpeechSettingsInput.ReplyVoice), SpeechErrorTexts.ReplyVoiceNotAllowed),
            _ => Refused(nameof(SpeechSettingsInput.LocalSttUrl), SpeechErrorTexts.AddressNotAllowed),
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

        var result = await mediator.Send(new TranscribeSpeechCommand(wav, query.Language), cancellationToken);
        return Answer(result);
    }

    [HttpGet("status")]
    public Task<SpeechStatus> GetStatus(CancellationToken cancellationToken) =>
        mediator.Send(new GetSpeechStatusQuery(), cancellationToken);

    private static bool IsWavContentType(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var parsed)
        && string.Equals(parsed.MediaType.Value, SpeechRules.WavMediaType, StringComparison.OrdinalIgnoreCase);

    private IActionResult Answer(SpeechTranscriptionResult result)
    {
        if (result.Failure is not { } failure)
        {
            return Ok(new SpeechTranscription(result.Text ?? string.Empty));
        }

        var body = new SpeechFailure(failure);
        switch (failure)
        {
            case SpeechFailureKind.NotConfigured:
                return Conflict(body);
            case SpeechFailureKind.Busy:
                if (result.RetryAfterSeconds is { } seconds)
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
