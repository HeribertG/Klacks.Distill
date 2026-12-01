// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

public enum MastodonCallKind
{
    Ok = 0,
    RateLimited = 1,
    SignInRequired = 2,
    Forbidden = 3,
    Gone = 4,
    Failed = 5,
    TooLarge = 6,
}
