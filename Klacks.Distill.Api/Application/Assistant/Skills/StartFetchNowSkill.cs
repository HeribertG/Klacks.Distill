// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Starts a pass now (direct action: no confirmation, like the fetch-now button).
/// </summary>
/// <param name="proposer">Proposes the action or runs it when it is direct</param>
public sealed class StartFetchNowSkill(IAssistantActionProposer proposer) : IAssistantActionSkill
{
    private const string Text =
        "Start reading new messages from all accounts now, like the 'fetch now' button. It runs at once (no confirmation) and returns started or already_running. It does not wait for the pass to finish.";

    public string Name => AssistantSkillNames.StartFetchNow;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters => [];

    public bool IsReadOnly => false;

    public McpExposure McpExposure => McpExposure.Propose;

    public AssistantActionKind ActionKind => AssistantActionKind.FetchNow;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        return proposer.ProposeAsync(new AssistantActionRequest(ActionKind, [], null), cancellationToken);
    }
}
