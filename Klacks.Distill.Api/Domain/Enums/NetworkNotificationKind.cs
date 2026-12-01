// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a notification of a network source says about the owner. Only these three are addressed to him; every other notification type
/// (a like, a new follower, a boost, a poll end) is noise and never becomes a record. Each value maps to one chat context.
/// </summary>
public enum NetworkNotificationKind
{
    Mention = 0,
    Reply = 1,
    DirectMessage = 2,
}
