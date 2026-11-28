// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Distill's own name for what went wrong in a Telegram call (decision D28). Telegram's error text is mapped to one of these and
/// never kept; only the name of the kind is logged. <see cref="NoFurtherDelivery"/>: Telegram has no further way to deliver a code
/// (every delivery type of this sign-in is used up); the code already sent stays valid.
/// </summary>
public enum TelegramErrorKind
{
    FloodWait = 0,
    SignInRequired = 1,
    PeerGone = 2,
    Unreachable = 3,
    MethodRefused = 4,
    ApiCredentialsInvalid = 5,
    ApiIdPublished = 6,
    PhoneNumberInvalid = 7,
    PhoneNumberBanned = 8,
    NotRegistered = 9,
    CodeInvalid = 10,
    CodeExpired = 11,
    PasswordNeeded = 12,
    PasswordInvalid = 13,
    SignInFailed = 14,
    Other = 15,
    NoFurtherDelivery = 16,
}
