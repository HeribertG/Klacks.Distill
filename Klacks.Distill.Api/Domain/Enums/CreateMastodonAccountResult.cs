// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum CreateMastodonAccountResult
{
    Created = 0,
    InvalidInstance = 1,
    InvalidName = 2,
    TokenRefused = 3,
    ScopeProblem = 4,
    AlreadyExists = 5,
    RateLimited = 6,
    ServerUnavailable = 7,
}
