// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// Maps a Telegram RPC error (code, error name with the number replaced by <c>X</c>, and that number, -1 when there is none; T0 result
/// R9) to Distill's own <see cref="TelegramCallException"/> (design 4.2; error names from core.telegram.org/api/errors, auth.sendCode,
/// auth.signIn, messages.getHistory). An unknown 420 counts as a flood wait, an unknown 401 as a lost session, a server error (5xx) or
/// the library's own timeout (a negative code) as unreachable, anything else unknown as Other. Telegram's error name never reaches the
/// exception message.
/// </summary>
public static class TelegramRpcErrors
{
    private const int FloodCode = 420;
    private const int UnauthorizedCode = 401;
    private const int ServerErrorCode = 500;

    private static readonly FrozenDictionary<string, TelegramErrorKind> ByName = new Dictionary<string, TelegramErrorKind>
    {
        ["FLOOD_WAIT_X"] = TelegramErrorKind.FloodWait,
        ["FLOOD_PREMIUM_WAIT_X"] = TelegramErrorKind.FloodWait,
        ["PHONE_NUMBER_FLOOD"] = TelegramErrorKind.FloodWait,
        ["PHONE_PASSWORD_FLOOD"] = TelegramErrorKind.FloodWait,
        ["API_ID_INVALID"] = TelegramErrorKind.ApiCredentialsInvalid,
        ["API_ID_PUBLISHED_FLOOD"] = TelegramErrorKind.ApiIdPublished,
        ["PHONE_NUMBER_INVALID"] = TelegramErrorKind.PhoneNumberInvalid,
        ["PHONE_NUMBER_BANNED"] = TelegramErrorKind.PhoneNumberBanned,
        ["PHONE_NUMBER_UNOCCUPIED"] = TelegramErrorKind.NotRegistered,
        ["PHONE_NUMBER_APP_SIGNUP_FORBIDDEN"] = TelegramErrorKind.NotRegistered,
        ["PHONE_CODE_INVALID"] = TelegramErrorKind.CodeInvalid,
        ["PHONE_CODE_EMPTY"] = TelegramErrorKind.CodeInvalid,
        ["PHONE_CODE_EXPIRED"] = TelegramErrorKind.CodeExpired,
        ["SEND_CODE_UNAVAILABLE"] = TelegramErrorKind.NoFurtherDelivery,
        ["SESSION_PASSWORD_NEEDED"] = TelegramErrorKind.PasswordNeeded,
        ["PASSWORD_HASH_INVALID"] = TelegramErrorKind.PasswordInvalid,
        ["AUTH_KEY_UNREGISTERED"] = TelegramErrorKind.SignInRequired,
        ["AUTH_KEY_INVALID"] = TelegramErrorKind.SignInRequired,
        ["AUTH_KEY_DUPLICATED"] = TelegramErrorKind.SignInRequired,
        ["SESSION_REVOKED"] = TelegramErrorKind.SignInRequired,
        ["SESSION_EXPIRED"] = TelegramErrorKind.SignInRequired,
        ["USER_DEACTIVATED"] = TelegramErrorKind.SignInRequired,
        ["USER_DEACTIVATED_BAN"] = TelegramErrorKind.SignInRequired,
        ["CHANNEL_PRIVATE"] = TelegramErrorKind.PeerGone,
        ["CHANNEL_INVALID"] = TelegramErrorKind.PeerGone,
        ["CHAT_ID_INVALID"] = TelegramErrorKind.PeerGone,
        ["PEER_ID_INVALID"] = TelegramErrorKind.PeerGone,
        ["AUTH_RESTART"] = TelegramErrorKind.SignInFailed,
        ["SIGN_IN_FAILED"] = TelegramErrorKind.SignInFailed,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static TelegramCallException Map(int code, string? errorName, int number)
    {
        if (errorName is not null && ByName.TryGetValue(errorName, out var kind))
        {
            return new TelegramCallException(kind, kind == TelegramErrorKind.FloodWait ? WaitOf(number) : null);
        }

        if (code == FloodCode)
        {
            return new TelegramCallException(TelegramErrorKind.FloodWait, WaitOf(number));
        }

        if (code == UnauthorizedCode)
        {
            return new TelegramCallException(TelegramErrorKind.SignInRequired);
        }

        return new TelegramCallException(code >= ServerErrorCode || code < 0 ? TelegramErrorKind.Unreachable : TelegramErrorKind.Other);
    }

    private static int? WaitOf(int number) => number > 0 ? number : null;
}
