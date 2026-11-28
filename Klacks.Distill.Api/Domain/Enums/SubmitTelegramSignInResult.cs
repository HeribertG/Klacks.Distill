// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum SubmitTelegramSignInResult
{
    Created = 0,
    Renewed = 1,
    PasswordRequired = 2,
    Refused = 3,
    Expired = 4,
    UnknownSignIn = 5,
    WrongPhase = 6,
    RateLimited = 7,
    TelegramUnavailable = 8,
    SessionMayRemain = 9,
}
