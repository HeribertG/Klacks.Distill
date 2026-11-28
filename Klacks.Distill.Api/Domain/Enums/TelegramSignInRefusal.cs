// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The body kind of a refused or failed sign-in step (<c>{ "kind": … }</c>); never Telegram's own text. Most are a 422;
/// <see cref="TryMuchLater"/> is the body of a 429 whose wait is longer than the capped Retry-After; <see cref="TooManyWaiting"/> is the
/// body of a start's 429 while the most sign-ins already wait (no Retry-After); <see cref="SessionMayRemain"/> is the
/// body of a 502 that ended a sign-in whose session Telegram may have authorized and that Distill could neither store nor confirm as
/// logged out (the user should look under Settings › Devices in Telegram). <see cref="RenewalSuperseded"/> (422) ends a renewal whose
/// account was renewed by another sign-in meanwhile: nothing was changed and the new session was logged out.
/// <see cref="NoFurtherDelivery"/> is the body of a resend's 409 when Telegram has no further way to deliver a code: the sign-in stays
/// and the code already sent stays valid.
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
    TryMuchLater = 10,
    SessionMayRemain = 11,
    RenewalSuperseded = 12,
    TooManyWaiting = 13,
    NoFurtherDelivery = 14,
}
