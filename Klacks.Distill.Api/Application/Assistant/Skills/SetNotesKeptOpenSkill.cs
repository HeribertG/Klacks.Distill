// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Keeps notes open (runs at once, with an undo card) or stops keeping them open (proposed, the owner confirms).
/// A missing or unreadable kept_open counts as false, the direction that needs the owner.
/// </summary>
/// <param name="proposer">Proposes the action or runs it when it is direct</param>
public sealed class SetNotesKeptOpenSkill(IAssistantActionProposer proposer) : IAssistantActionSkill
{
    private const string Text =
        "Keep notes open (kept_open=true: they stay open even when the message was read elsewhere) or stop keeping them open (kept_open=false). Use the ids from list_notes, search_notes or get_note, 1 to 20 at a time. kept_open=true runs at once; kept_open=false is only proposed: the owner confirms it on the card or by answering yes, and until then nothing changes.";

    public string Name => AssistantSkillNames.SetNotesKeptOpen;

    public string Description => Text;

    private const bool WhenMissing = false;

    public IReadOnlyList<SkillParameter> Parameters =>
    [
        new SkillParameter(AssistantSkillParameterNames.NoteIds, "The ids of the notes (1 to 20).", SkillParameterType.IdList, Required: true),
        new SkillParameter(AssistantSkillParameterNames.KeptOpen, "true keeps them open, false stops keeping them open.", SkillParameterType.Boolean, Required: true),
    ];

    public bool IsReadOnly => false;

    public McpExposure McpExposure => McpExposure.Propose;

    public AssistantActionKind ActionKind => AssistantActionKind.NotesKeptOpen;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        AssistantIdListReader.TryRead(parameters.GetValueOrDefault(AssistantSkillParameterNames.NoteIds), out var ids);
        var keptOpen = SkillParameterReader.Read(parameters, AssistantSkillParameterNames.KeptOpen, WhenMissing);
        return proposer.ProposeAsync(new AssistantActionRequest(ActionKind, ids, AssistantActionFlag.Of(keptOpen)), cancellationToken);
    }
}
