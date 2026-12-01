// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum RenewMastodonTokenResult
{
    Renewed = 0,
    UnknownAccount = 1,
    NotMastodonAccount = 2,
    ScopeProblem = 3,
    WrongAccount = 4,
    TokenRefused = 5,
    RateLimited = 6,
    ServerUnavailable = 7,
}
