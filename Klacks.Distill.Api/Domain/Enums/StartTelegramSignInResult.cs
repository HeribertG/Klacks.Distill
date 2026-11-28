// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum StartTelegramSignInResult
{
    Started = 0,
    TooManyPending = 1,
    UnknownAccount = 2,
    NotTelegramAccount = 3,
    Refused = 4,
    RateLimited = 5,
    TelegramUnavailable = 6,
    InvalidName = 7,
    Completed = 8,
    AlreadyRenewing = 9,
    SessionMayRemain = 10,
}
