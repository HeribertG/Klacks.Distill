// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Proposes a new daily token limit; the owner confirms.
/// </summary>
/// <param name="proposer">Proposes the action or runs it when it is direct</param>
public sealed class SetDailyTokenLimitSkill(IAssistantActionProposer proposer) : IAssistantActionSkill
{
    private const int NotGiven = -1;

    private const string Text =
        "Propose a new daily token limit (shared by the mail processing and this assistant); 0 switches the AI off. Nothing changes until the owner confirms on the card or answers yes.";

    public string Name => AssistantSkillNames.SetDailyTokenLimit;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters =>
    [
        new SkillParameter(AssistantSkillParameterNames.Tokens, "The new daily limit in tokens, from 0 (AI off) to 100000000.", SkillParameterType.Integer, Required: true),
    ];

    public bool IsReadOnly => false;

    public McpExposure McpExposure => McpExposure.Propose;

    public AssistantActionKind ActionKind => AssistantActionKind.DailyTokenLimit;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var tokens = SkillParameterReader.Read(parameters, AssistantSkillParameterNames.Tokens, NotGiven);
        return proposer.ProposeAsync(new AssistantActionRequest(ActionKind, [], AssistantActionValueRules.Budget(tokens)), cancellationToken);
    }
}
