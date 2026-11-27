// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Slack;

public enum SlackCallKind
{
    Ok = 0,
    RateLimited = 1,
    SignInRequired = 2,
    MissingScope = 3,
    SearchUnavailable = 4,
    ConversationGone = 5,
    Failed = 6,
}
