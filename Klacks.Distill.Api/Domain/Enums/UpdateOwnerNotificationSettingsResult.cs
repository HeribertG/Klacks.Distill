// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum UpdateOwnerNotificationSettingsResult
{
    Updated = 0,
    LanguageRefused = 1,
    LinkBaseUrlRefused = 2,
    BotTokenRefused = 3,
    BotUnreachable = 4,
}
