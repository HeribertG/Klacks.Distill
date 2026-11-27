// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum CreateSlackAccountResult
{
    Created = 0,
    TokenRefused = 1,
    MissingScopes = 2,
    AlreadyExists = 3,
    RateLimited = 4,
    SlackUnavailable = 5,
    InvalidName = 6,
}
