// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Limits of the notification routes. <see cref="SettingsBodyBytes"/>: the settings body carries the bot token, a secret, so it is
/// held to the limit of every route that takes one and a bigger body is refused with 413 before it is read. The routes that take no
/// body read none.
/// </summary>
public static class OwnerNotificationRequestLimits
{
    public const int SettingsBodyBytes = SecretRequestLimits.MaxBodyBytes;
}
