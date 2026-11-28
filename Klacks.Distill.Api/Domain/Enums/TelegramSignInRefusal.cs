// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Why a Telegram sign-in step was refused, as the 422 body names it (<c>{ "kind": … }</c>); never Telegram's own text.
/// </summary>
public enum TelegramSignInRefusal
{
    ApiCredentialsInvalid = 0,
    ApiIdPublished = 1,
    PhoneNumberInvalid = 2,
    PhoneNumberBanned = 3,
    NotRegistered = 4,
    CodeInvalid = 5,
    PasswordInvalid = 6,
    WrongAccount = 7,
    AccountAlreadyExists = 8,
    EmailLoginRequired = 9,
}
