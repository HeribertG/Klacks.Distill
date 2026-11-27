// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum ChatContext
{
    DirectMessage = 0,
    GroupMessage = 1,
    ThreadReply = 2,
    Mention = 3,
}
