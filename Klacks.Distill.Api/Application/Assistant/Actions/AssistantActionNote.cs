// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// One note on an action card: its id and its topic as stored (read by id, never from the model). The string form shows the id only.
/// </summary>
/// <param name="Id">The id of the message reference the note belongs to</param>
/// <param name="Topic">The note's title as stored</param>
public sealed record AssistantActionNote(Guid Id, string Topic)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(" = ").Append(Id);
        return true;
    }
}
