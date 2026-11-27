// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// A note made without AI together with the kind of its gist, as <see cref="NotifyOnlyNoteFactory"/> decided both. The string form
/// shows the gist kind only, never the note (its gist can be the other person's words).
/// </summary>
/// <param name="Note">Topic, gist, importance and the other fields of the note</param>
/// <param name="GistKind">Preview, Template or ContentLabel; never Summary</param>
internal sealed record NotifyOnlyNote(DistilledNote Note, NoteGistKind GistKind)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(GistKind)).Append(" = ").Append(GistKind);
        return true;
    }
}
