// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a sign-in step led to: signed in, the two-step password is needed next, or the number has no account yet (Distill never
/// registers one).
/// </summary>
public enum TelegramAuthorizationStep
{
    Authorized = 0,
    PasswordRequired = 1,
    SignUpRequired = 2,
}
