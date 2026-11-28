// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How Telegram delivered a login code: in the Telegram app, by SMS, or another way (call, flash call, e-mail).
/// </summary>
public enum TelegramCodeDelivery
{
    App = 0,
    Sms = 1,
    Other = 2,
}
