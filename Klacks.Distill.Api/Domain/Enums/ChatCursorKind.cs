// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum ChatCursorKind
{
    Conversation = 0,
    Thread = 1,
    MentionSearch = 2,
    OwnMessageSearch = 3,
}
