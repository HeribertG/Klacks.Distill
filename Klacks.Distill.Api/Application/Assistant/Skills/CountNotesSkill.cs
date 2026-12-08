// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Counts the owner's notes under the filters of a note list (state, kind, importance, account, deadline, local days) and answers with
/// numbers only: the total and the split per state. It is the one call for a "how many" question. Read-only; the repository applies
/// the AI exclusion and the account mode, and no text of a note or a message leaves it.
/// </summary>
/// <param name="repository">The model-facing read repository</param>
/// <param name="clock">Turns a day of the owner into the UTC range the filter reads</param>
public sealed class CountNotesSkill(IAssistantReadRepository repository, IDistillClock clock) : IAssistantSkill
{
    private const string Text =
        "Count the owner's notes, filtered like list_notes, and get only numbers: total and byState (open, done, and steppedBack: the part of done that Distill marked \"read\", \"moved\" or \"deleted\" itself because the message was read, moved or deleted in its source; open + done is all notes). Use it once for every \"how many\" question, for example the notes received today (received_on = today's date).";

    public string Name => AssistantSkillNames.CountNotes;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters => AssistantNoteQueryReader.CountParameters;

    public bool IsReadOnly => true;

    public McpExposure McpExposure => McpExposure.Read;

    public async Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        if (!AssistantNoteQueryReader.TryRead(parameters, clock, NoteStateFilter.All, out var query, out var errorCode))
        {
            return SkillResult.Failure(errorCode);
        }

        var byState = await repository.CountNotesByStateAsync(query, cancellationToken);
        var total = query.State switch
        {
            NoteStateFilter.Open => byState.Open,
            NoteStateFilter.SteppedBack => byState.SteppedBack,
            NoteStateFilter.Done => byState.Done,
            _ => byState.Open + byState.Done,
        };
        return SkillResult.Ok(new AssistantNoteCountResult(total, byState));
    }
}
