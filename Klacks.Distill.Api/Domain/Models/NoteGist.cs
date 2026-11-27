// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The gist of a note together with what it is, decided in one place so the two never drift apart. The string form shows the kind
/// only, never the text (it can be the other person's words).
/// </summary>
/// <param name="Text">The gist as stored</param>
/// <param name="Kind">Whether the text is a model's summary, the other person's words, Distill's own sentence or a label key</param>
public sealed record NoteGist(string Text, NoteGistKind Kind)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind);
        return true;
    }
}
