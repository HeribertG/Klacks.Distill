// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Proposes the voice of spoken replies; the owner confirms.
/// </summary>
/// <param name="proposer">Proposes the action or runs it when it is direct</param>
public sealed class SetReplyVoiceSkill(IAssistantActionProposer proposer) : IAssistantActionSkill
{
    private const string Text =
        "Propose the voice that reads the answers aloud: F1 to F5 are female, M1 to M5 male. Nothing changes until the owner confirms on the card or answers yes.";

    public string Name => AssistantSkillNames.SetReplyVoice;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters =>
    [
        new SkillParameter(AssistantSkillParameterNames.Voice, "The voice.", SkillParameterType.Enum, Required: true, SpeechVoiceIds.All),
    ];

    public bool IsReadOnly => false;

    public McpExposure McpExposure => McpExposure.Propose;

    public AssistantActionKind ActionKind => AssistantActionKind.ReplyVoice;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var voice = SkillParameterReader.Read<string>(parameters, AssistantSkillParameterNames.Voice)?.Trim();
        var listed = SpeechVoiceIds.All.FirstOrDefault(entry => string.Equals(entry, voice, StringComparison.OrdinalIgnoreCase));
        return proposer.ProposeAsync(new AssistantActionRequest(ActionKind, [], listed), cancellationToken);
    }
}
