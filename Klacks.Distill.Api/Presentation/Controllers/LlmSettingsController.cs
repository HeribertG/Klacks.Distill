// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// LLM settings: providers with their key (create, change, delete), models, and the default model. Keys are accepted and never
/// returned. A provider body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read. A refusal the
/// handler decides (endpoint not allowed, name empty after cleaning) is a 400 with the problem-details key of the field. Adding and
/// changing a provider need a fresh sign-in (its endpoint decides where the messages go); a new endpoint is a security alert. The model
/// update runs for every enabled provider or, on the provider route, for that one provider only (the UI calls it right after a key was
/// saved); both answer 409 while another update runs. While the IT lock is on (<see cref="ProviderSettingsLockAttribute"/>), creating,
/// changing, deleting and discovering providers answer 403; reading, the model update and the model choice stay open.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/llm")]
public sealed class LlmSettingsController(IMediator mediator) : ControllerBase
{
    [HttpGet("providers")]
    public Task<List<LlmProviderSummary>> ListProviders(CancellationToken cancellationToken) =>
        mediator.Send(new ListLlmProvidersQuery(), cancellationToken);

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [ProviderSettingsLock]
    [HttpPost("providers")]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> CreateProvider([FromBody] LlmProviderCreateInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new CreateLlmProviderCommand(input, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id), cancellationToken);
        return result switch
        {
            CreateLlmProviderResult.Created => NoContent(),
            CreateLlmProviderResult.DuplicateProviderId => Conflict(),
            CreateLlmProviderResult.InvalidProviderName => Refused(nameof(LlmProviderCreateInput.ProviderName), LlmSettingsErrorTexts.NameEmptyAfterCleaning),
            _ => Refused(nameof(LlmProviderCreateInput.BaseUrl), LlmSettingsErrorTexts.EndpointNotAllowed),
        };
    }

    [ProviderSettingsLock]
    [HttpPost("providers/discover")]
    public async Task<IActionResult> DiscoverProviders([FromBody] DiscoverLlmProvidersInput? input, CancellationToken cancellationToken)
    {
        var discovery = await mediator.Send(new DiscoverLlmProvidersQuery(input?.WebSearch ?? false), cancellationToken);
        return discovery is null ? Conflict() : Ok(discovery);
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [ProviderSettingsLock]
    [HttpPut("providers/{providerId}")]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> UpdateProvider(
        string providerId, [FromBody] LlmProviderUpdateInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new UpdateLlmProviderCommand(providerId, input, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id),
            cancellationToken);
        return result switch
        {
            UpdateLlmProviderResult.Updated => NoContent(),
            UpdateLlmProviderResult.UnknownProvider => NotFound(),
            UpdateLlmProviderResult.InvalidProviderName => Refused(nameof(LlmProviderUpdateInput.ProviderName), LlmSettingsErrorTexts.NameEmptyAfterCleaning),
            _ => Refused(nameof(LlmProviderUpdateInput.BaseUrl), LlmSettingsErrorTexts.EndpointNotAllowed),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [ProviderSettingsLock]
    [HttpDelete("providers/{providerId}")]
    public async Task<IActionResult> DeleteProvider(string providerId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new DeleteLlmProviderCommand(providerId), cancellationToken);
        return result switch
        {
            DeleteLlmProviderResult.Deleted => NoContent(),
            DeleteLlmProviderResult.UnknownProvider => NotFound(),
            _ => Conflict(),
        };
    }

    [HttpGet("administration")]
    public Task<LlmAdministrationSummary> GetAdministration(CancellationToken cancellationToken) =>
        mediator.Send(new GetLlmAdministrationQuery(), cancellationToken);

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

    [HttpPost("models/sync")]
    public async Task<IActionResult> SyncModels(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SyncLlmModelsCommand(), cancellationToken);
        return result is null ? Conflict() : Ok(result);
    }

    [HttpPost("providers/{providerId}/models/sync")]
    public async Task<IActionResult> SyncProviderModels(string providerId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SyncLlmModelsCommand(providerId), cancellationToken);
        return result is null ? Conflict() : Ok(result);
    }

    [HttpGet("models/sync-log")]
    public Task<List<LlmModelSyncLogEntry>> ListModelSyncLog(
        [FromQuery] LlmModelSyncLogQueryInput query, CancellationToken cancellationToken) =>
        mediator.Send(new ListLlmModelSyncLogQuery(query.Limit), cancellationToken);

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("models/{modelId}/enabled")]
    public async Task<IActionResult> SetModelEnabled(string modelId, [FromBody] LlmModelEnabledInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetLlmModelEnabledCommand(modelId, input.IsEnabled!.Value), cancellationToken);
        return result switch
        {
            SetLlmModelEnabledResult.Done => NoContent(),
            SetLlmModelEnabledResult.UnknownModel => NotFound(),
            _ => Conflict(),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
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

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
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

    private IActionResult Refused(string key, string text)
    {
        ModelState.AddModelError(key, text);
        return ValidationProblem(ModelState);
    }
}
