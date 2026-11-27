// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The check constraints of <c>message_ref</c>. <see cref="TelegramExcluded"/> stores a Telegram reference only with
/// <c>excluded_from_ai = true</c>, so no code path can make a Telegram message eligible for a model (the trigger of the messenger
/// migration already keeps the flag from being cleared).
/// </summary>
public static class MessageRefCheckConstraints
{
    public const string TelegramExcludedName = "ck_message_ref_telegram_excluded";

    public static string TelegramExcluded { get; } =
        $"platform <> {(int)MessagePlatform.Telegram} OR excluded_from_ai = true";
}
