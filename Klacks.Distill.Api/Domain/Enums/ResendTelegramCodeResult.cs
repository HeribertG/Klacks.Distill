// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum ResendTelegramCodeResult
{
    Resent = 0,
    UnknownSignIn = 1,
    TooEarly = 2,
    RateLimited = 3,
    TelegramUnavailable = 4,
    SessionMayRemain = 5,
    WrongPhase = 6,
    NoFurtherDelivery = 7,
}
