// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum SlackTokenCheckKind
{
    Valid = 0,
    Refused = 1,
    MissingScopes = 2,
    RateLimited = 3,
    Unavailable = 4,
}
