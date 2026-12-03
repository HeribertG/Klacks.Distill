// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum SendTestNotificationState
{
    Sent = 0,
    NotReady = 1,
    Cooldown = 2,
}
