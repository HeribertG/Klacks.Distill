// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What an open link shows: exactly the message, a search that finds it, only the mailbox's start page, or only the program (the
/// link starts the application, not the message; Telegram private chats). Serialised as its name;
/// append new values at the end, never renumber.
/// </summary>
public enum NoteOpenLinkKind
{
    Exact = 0,
    Search = 1,
    Mailbox = 2,
    App = 3,
}
