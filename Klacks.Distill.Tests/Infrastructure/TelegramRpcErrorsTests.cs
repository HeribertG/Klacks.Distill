// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Every Telegram error the design names maps to one of Distill's own kinds (design 4.2); an unknown one is Other, a server error is
/// Unreachable, and the wait of a flood error is kept. The library reports a missing number as -1 (T0 result R9).
/// </summary>
[TestFixture]
public class TelegramRpcErrorsTests
{
    [TestCase(420, "FLOOD_WAIT_X", 30, TelegramErrorKind.FloodWait, 30)]
    [TestCase(420, "FLOOD_PREMIUM_WAIT_X", 7, TelegramErrorKind.FloodWait, 7)]
    [TestCase(420, "SOMETHING_WAIT_X", 12, TelegramErrorKind.FloodWait, 12)]
    [TestCase(420, "FLOOD_WAIT_X", -1, TelegramErrorKind.FloodWait, null)]
    [TestCase(400, "PHONE_NUMBER_FLOOD", -1, TelegramErrorKind.FloodWait, null)]
    [TestCase(400, "PHONE_PASSWORD_FLOOD", -1, TelegramErrorKind.FloodWait, null)]
    [TestCase(400, "API_ID_INVALID", -1, TelegramErrorKind.ApiCredentialsInvalid, null)]
    [TestCase(400, "API_ID_PUBLISHED_FLOOD", -1, TelegramErrorKind.ApiIdPublished, null)]
    [TestCase(400, "PHONE_NUMBER_INVALID", -1, TelegramErrorKind.PhoneNumberInvalid, null)]
    [TestCase(400, "PHONE_NUMBER_BANNED", -1, TelegramErrorKind.PhoneNumberBanned, null)]
    [TestCase(400, "PHONE_NUMBER_UNOCCUPIED", -1, TelegramErrorKind.NotRegistered, null)]
    [TestCase(400, "PHONE_NUMBER_APP_SIGNUP_FORBIDDEN", -1, TelegramErrorKind.NotRegistered, null)]
    [TestCase(400, "PHONE_CODE_INVALID", -1, TelegramErrorKind.CodeInvalid, null)]
    [TestCase(400, "PHONE_CODE_EMPTY", -1, TelegramErrorKind.CodeInvalid, null)]
    [TestCase(400, "PHONE_CODE_EXPIRED", -1, TelegramErrorKind.CodeExpired, null)]
    [TestCase(401, "SESSION_PASSWORD_NEEDED", -1, TelegramErrorKind.PasswordNeeded, null)]
    [TestCase(400, "PASSWORD_HASH_INVALID", -1, TelegramErrorKind.PasswordInvalid, null)]
    [TestCase(401, "AUTH_KEY_UNREGISTERED", -1, TelegramErrorKind.SignInRequired, null)]
    [TestCase(401, "AUTH_KEY_INVALID", -1, TelegramErrorKind.SignInRequired, null)]
    [TestCase(401, "SESSION_REVOKED", -1, TelegramErrorKind.SignInRequired, null)]
    [TestCase(401, "SESSION_EXPIRED", -1, TelegramErrorKind.SignInRequired, null)]
    [TestCase(401, "USER_DEACTIVATED", -1, TelegramErrorKind.SignInRequired, null)]
    [TestCase(401, "USER_DEACTIVATED_BAN", -1, TelegramErrorKind.SignInRequired, null)]
    [TestCase(406, "AUTH_KEY_DUPLICATED", -1, TelegramErrorKind.SignInRequired, null)]
    [TestCase(401, "SOMETHING_NEW", -1, TelegramErrorKind.SignInRequired, null)]
    [TestCase(406, "CHANNEL_PRIVATE", -1, TelegramErrorKind.PeerGone, null)]
    [TestCase(400, "CHAT_ID_INVALID", -1, TelegramErrorKind.PeerGone, null)]
    [TestCase(400, "PEER_ID_INVALID", -1, TelegramErrorKind.PeerGone, null)]
    [TestCase(400, "CHANNEL_INVALID", -1, TelegramErrorKind.PeerGone, null)]
    [TestCase(500, "AUTH_RESTART", -1, TelegramErrorKind.SignInFailed, null)]
    [TestCase(400, "SIGN_IN_FAILED", -1, TelegramErrorKind.SignInFailed, null)]
    [TestCase(400, "SEND_CODE_UNAVAILABLE", -1, TelegramErrorKind.NoFurtherDelivery, null)]
    [TestCase(500, "INTERNAL", -1, TelegramErrorKind.Unreachable, null)]
    [TestCase(-503, "Timeout", -1, TelegramErrorKind.Unreachable, null)]
    [TestCase(400, "SOMETHING_NEW", -1, TelegramErrorKind.Other, null)]
    [TestCase(400, null, -1, TelegramErrorKind.Other, null)]
    public void A_telegram_error_maps_to_distills_own_kind(int code, string? message, int x, TelegramErrorKind expected, int? retryAfter)
    {
        var mapped = TelegramRpcErrors.Map(code, message, x);

        mapped.Kind.ShouldBe(expected);
        mapped.RetryAfterSeconds.ShouldBe(retryAfter);
        if (message is not null)
        {
            mapped.Message.ShouldNotContain(message);
        }
    }
}
