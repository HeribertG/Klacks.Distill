// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Marks notes done (proposed, the owner confirms) or not done (runs at once, with an undo card). A missing or unreadable done
/// counts as true, the direction that needs the owner.
/// </summary>
/// <param name="proposer">Proposes the action or runs it when it is direct</param>
public sealed class SetNotesDoneSkill(IAssistantActionProposer proposer) : IAssistantActionSkill
{
    private const string Text =
        "Mark notes as done (done=true) or as not done any more (done=false); 'archive' or 'give up' a note also means done. Use the ids from list_notes, search_notes or get_note, 1 to 20 at a time. done=false runs at once; done=true is only proposed: the owner confirms it on the card or by answering yes, and until then nothing is done.";

    public string Name => AssistantSkillNames.SetNotesDone;

    public string Description => Text;

    private const bool WhenMissing = true;

    public IReadOnlyList<SkillParameter> Parameters =>
    [
        new SkillParameter(AssistantSkillParameterNames.NoteIds, "The ids of the notes (1 to 20).", SkillParameterType.IdList, Required: true),
        new SkillParameter(AssistantSkillParameterNames.Done, "true marks them done, false marks them not done.", SkillParameterType.Boolean, Required: true),
    ];

    public bool IsReadOnly => false;

    public McpExposure McpExposure => McpExposure.Propose;

    public AssistantActionKind ActionKind => AssistantActionKind.NotesDone;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        AssistantIdListReader.TryRead(parameters.GetValueOrDefault(AssistantSkillParameterNames.NoteIds), out var ids);
        var done = SkillParameterReader.Read(parameters, AssistantSkillParameterNames.Done, WhenMissing);
        return proposer.ProposeAsync(new AssistantActionRequest(ActionKind, ids, AssistantActionFlag.Of(done)), cancellationToken);
    }
}
