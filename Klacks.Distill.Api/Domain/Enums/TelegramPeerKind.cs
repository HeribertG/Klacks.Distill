// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The kind of a Telegram chat: a user (private 1:1 chat), a basic group, a supergroup, or a broadcast channel (never read).
/// </summary>
public enum TelegramPeerKind
{
    User = 0,
    BasicGroup = 1,
    Supergroup = 2,
    Channel = 3,
}
