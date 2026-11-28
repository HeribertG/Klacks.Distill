// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What Microsoft Graph answered to the lookup of one mail by its Message-ID.
/// </summary>
public enum GraphWebLinkLookupKind
{
    Found = 0,
    NotFound = 1,
    Ambiguous = 2,
    RateLimited = 3,
    Forbidden = 4,
    Unauthorized = 5,
    Unavailable = 6,
}
