// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// A request the read-only allow-list refused before anything was sent. <see cref="RequestName"/> is the name of the refused request
/// type (for example <c>Auth_LogOut</c> outside its scope; for a wrapper the innermost refused request), which is not secret; the
/// message names nothing else.
/// </summary>
/// <param name="requestName">The plain type name of the refused request</param>
public sealed class TelegramMethodRefusedException(string requestName)
    : Exception($"Telegram request refused by the read-only allow-list: {requestName}")
{
    public string RequestName { get; } = requestName;
}
