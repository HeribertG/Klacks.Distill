// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Telegram's answer to a code request: the <see cref="PhoneCodeHash"/> that the sign-in must send back (kept in memory only, never
/// logged), how the code was delivered, and whether Telegram instead demands that a login e-mail be set up first (Distill then stops:
/// it never sends an e-mail verification). <see cref="AlreadyAuthorized"/> is true when Telegram answered the code request with a
/// finished authorization (<c>auth.sentCodeSuccess</c>, T0 result R8): the connection is then signed in already, no code is needed,
/// and the sign-in continues as after a correct code (the hash is then empty). A class, not a record, so its text form never shows
/// the hash. <see cref="CodeType"/> and <see cref="NextCodeType"/> are the names Telegram gave the way of this code and of the next one
/// (for example <c>Auth_SentCodeTypeApp</c> and <c>Sms</c>); they name a way only, never the code or the number, and are only logged.
/// </summary>
/// <param name="phoneCodeHash">Telegram's handle of this code request</param>
/// <param name="delivery">How the code reached the user</param>
/// <param name="emailSetupRequired">True when Telegram asks for a login e-mail first</param>
/// <param name="alreadyAuthorized">True when the code request itself signed the connection in</param>
/// <param name="codeType">Telegram's name of the way this code went; null when Telegram named none</param>
/// <param name="nextCodeType">Telegram's name of the way a new code would go; null when Telegram named none</param>
public sealed class TelegramSentCode(
    string phoneCodeHash,
    TelegramCodeDelivery delivery,
    bool emailSetupRequired,
    bool alreadyAuthorized = false,
    string? codeType = null,
    string? nextCodeType = null)
{
    public string PhoneCodeHash { get; } = phoneCodeHash;

    public TelegramCodeDelivery Delivery { get; } = delivery;

    public bool EmailSetupRequired { get; } = emailSetupRequired;

    public bool AlreadyAuthorized { get; } = alreadyAuthorized;

    public string? CodeType { get; } = codeType;

    public string? NextCodeType { get; } = nextCodeType;
}
