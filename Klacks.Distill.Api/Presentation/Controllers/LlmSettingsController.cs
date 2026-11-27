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
/// LLM settings: providers with their key, models, and the default model. Keys are accepted and never returned. A provider body
/// over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/llm")]
public sealed class LlmSettingsController(IMediator mediator) : ControllerBase
{
    [HttpGet("providers")]
    public Task<List<LlmProviderSummary>> ListProviders(CancellationToken cancellationToken) =>
        mediator.Send(new ListLlmProvidersQuery(), cancellationToken);

    [HttpPut("providers/{providerId}")]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> UpdateProvider(
        string providerId, [FromBody] LlmProviderUpdateInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateLlmProviderCommand(providerId, input), cancellationToken);
        return result switch
        {
            UpdateLlmProviderResult.Updated => NoContent(),
            UpdateLlmProviderResult.UnknownProvider => NotFound(),
            _ => BadRequest(),
        };
    }

    [HttpGet("models")]
    public Task<List<LlmModelSummary>> ListModels(CancellationToken cancellationToken) =>
        mediator.Send(new ListLlmModelsQuery(), cancellationToken);

    [HttpPost("models")]
    public async Task<IActionResult> AddModel([FromBody] LlmModelInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new AddLlmModelCommand(input), cancellationToken);
        return result switch
        {
            AddLlmModelResult.Added => NoContent(),
            AddLlmModelResult.UnknownProvider => NotFound(),
            _ => Conflict(),
        };
    }

    [HttpDelete("models/{modelId}")]
    public async Task<IActionResult> DeleteModel(string modelId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new DeleteLlmModelCommand(modelId), cancellationToken);
        return result switch
        {
            DeleteLlmModelResult.Deleted => NoContent(),
            DeleteLlmModelResult.UnknownModel => NotFound(),
            _ => Conflict(),
        };
    }

    [HttpPut("models/{modelId}/default")]
    public async Task<IActionResult> SetDefaultModel(string modelId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetDefaultLlmModelCommand(modelId), cancellationToken);
        return result switch
        {
            SetDefaultLlmModelResult.Done => NoContent(),
            SetDefaultLlmModelResult.UnknownModel => NotFound(),
            _ => Conflict(),
        };
    }
}
