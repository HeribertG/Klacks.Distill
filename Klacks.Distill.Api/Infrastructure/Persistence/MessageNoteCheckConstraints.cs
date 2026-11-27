// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The check constraints of <c>message_note</c>. <see cref="GistKindMatchesAi"/> allows the gist kind Summary exactly on a note written
/// by a model (<c>without_ai = false</c>), so a note without AI can never pass for a model's summary and the other way round.
/// </summary>
public static class MessageNoteCheckConstraints
{
    public const string GistKindMatchesAiName = "ck_message_note_gist_kind_matches_ai";

    public static string GistKindMatchesAi { get; } =
        $"(without_ai = false AND gist_kind = {(int)NoteGistKind.Summary}) OR (without_ai = true AND gist_kind <> {(int)NoteGistKind.Summary})";
}
