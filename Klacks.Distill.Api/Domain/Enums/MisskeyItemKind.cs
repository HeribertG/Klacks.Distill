// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a Misskey message reference points at: a note (read with the notification list, re-read with <c>notes/show</c>) or a chat
/// message (read with <c>chat/history</c>, re-read with <c>chat/messages/show</c>). Notes and chat messages are separate id spaces.
/// </summary>
public enum MisskeyItemKind
{
    Note = 0,
    Chat = 1,
}
