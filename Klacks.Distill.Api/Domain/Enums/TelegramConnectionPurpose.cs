// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a Telegram connection is opened for; the read-only allow-list depends on it: a sign-in, a reading pass, a connection test, or
/// the removal of an account (log-out only).
/// </summary>
public enum TelegramConnectionPurpose
{
    SignIn = 0,
    Pass = 1,
    Test = 2,
    Removal = 3,
}
