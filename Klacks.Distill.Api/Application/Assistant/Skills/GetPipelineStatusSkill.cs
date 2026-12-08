// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Reports whether a pass of the pipeline runs, whether polling is on and how often, how the last pass ended, and the note counts
/// per state from the assistant's own repository (notes excluded from AI are not counted). The counters of a pass are left out: they
/// count messages that never reach a model. Read-only.
/// </summary>
/// <param name="status">The handler of the pipeline status query</param>
/// <param name="repository">The model-facing read repository, for the note counts</param>
public sealed class GetPipelineStatusSkill(
    IRequestHandler<GetPipelineStatusQuery, PipelineStatus> status, IAssistantReadRepository repository) : IAssistantSkill
{
    private const string Text =
        "Get the state of the mail pipeline: whether a pass runs now, whether polling is on and its interval, how the last pass ended, and how many notes are open and done (steppedBack is the part of done that Distill marked \"read\" or \"moved\" itself).";

    public string Name => AssistantSkillNames.GetPipelineStatus;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters => [];

    public bool IsReadOnly => true;

    public McpExposure McpExposure => McpExposure.Read;

    public async Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var current = await status.Handle(new GetPipelineStatusQuery(), cancellationToken);
        var counts = await repository.CountNotesByStateAsync(cancellationToken);
        var lastPass = current.LastPass is { } pass ? new AssistantLastPassItem(pass.StartedUtc, pass.FinishedUtc, pass.Outcome) : null;
        return SkillResult.Ok(new AssistantPipelineStatusResult(
            current.Running, current.RunningSinceUtc, current.PollingEnabled, current.PollIntervalMinutes, lastPass, counts));
    }
}
