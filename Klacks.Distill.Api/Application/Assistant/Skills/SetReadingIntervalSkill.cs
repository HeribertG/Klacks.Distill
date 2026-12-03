// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Proposes new minutes between two automatic passes; the owner confirms. A missing or unreadable number is refused.
/// </summary>
/// <param name="proposer">Proposes the action</param>
public sealed class SetReadingIntervalSkill(IAssistantActionProposer proposer) : IAssistantActionSkill
{
    private const int NotGiven = -1;

    private const string Text =
        "Propose a new interval for automatic reading, in minutes between two passes. Nothing changes until the owner confirms on the card or answers yes.";

    public string Name => AssistantSkillNames.SetReadingInterval;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters =>
    [
        new SkillParameter(AssistantSkillParameterNames.Minutes, "Minutes between two automatic passes, from 5 to 1440 (once a day).", SkillParameterType.Integer, Required: true),
    ];

    public bool IsReadOnly => false;

    public McpExposure McpExposure => McpExposure.Propose;

    public AssistantActionKind ActionKind => AssistantActionKind.ReadingInterval;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var minutes = SkillParameterReader.Read(parameters, AssistantSkillParameterNames.Minutes, NotGiven);
        return proposer.ProposeAsync(new AssistantActionRequest(ActionKind, [], AssistantActionValueRules.Interval(minutes)), cancellationToken);
    }
}
