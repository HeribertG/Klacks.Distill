// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Speech input: the settings (engine, address and key of the local speech service; the key is accepted and never returned, and a
/// settings body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read). A refusal the handler
/// decides (address not allowed or missing) is a 400 with the problem-details key of the field.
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
            _ => Refused(nameof(SpeechSettingsInput.LocalSttUrl), SpeechErrorTexts.AddressNotAllowed),
        };
    }

    private IActionResult Refused(string key, string text)
    {
        ModelState.AddModelError(key, text);
        return ValidationProblem(ModelState);
    }
}
