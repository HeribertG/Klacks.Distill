// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The external id of a Misskey message: <c>note:</c> followed by a note id, or <c>chat:</c> followed by a chat message id. Notes and
/// chat messages are separate id spaces, so the prefix tells the re-read which route to use. Both ids pass <see cref="MisskeyId"/>;
/// anything else is refused and never stored.
/// </summary>
public static class MisskeyExternalId
{
    public const string NotePrefix = "note:";
    public const string ChatPrefix = "chat:";

    private const string NotAnIdMessage = "A Misskey id is 10 to 26 ASCII letters and digits.";

    public static string ForNote(string noteId) => NotePrefix + Checked(noteId, nameof(noteId));

    public static string ForChat(string messageId) => ChatPrefix + Checked(messageId, nameof(messageId));

    public static bool TryParse(string? externalId, out MisskeyItemKind kind, [NotNullWhen(true)] out string? id)
    {
        kind = MisskeyItemKind.Note;
        id = null;
        if (externalId is null)
        {
            return false;
        }

        if (externalId.StartsWith(NotePrefix, StringComparison.Ordinal))
        {
            kind = MisskeyItemKind.Note;
            id = externalId[NotePrefix.Length..];
        }
        else if (externalId.StartsWith(ChatPrefix, StringComparison.Ordinal))
        {
            kind = MisskeyItemKind.Chat;
            id = externalId[ChatPrefix.Length..];
        }
        else
        {
            return false;
        }

        if (!MisskeyId.IsId(id))
        {
            id = null;
            return false;
        }

        return true;
    }

    private static string Checked(string id, string parameter) =>
        MisskeyId.IsId(id) ? id : throw new ArgumentException(NotAnIdMessage, parameter);
}
