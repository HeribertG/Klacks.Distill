// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum StartMicrosoftSignInResult
{
    Started = 0,
    NotConfigured = 1,
    TooManyPending = 2,
    MicrosoftUnavailable = 3,
    UnknownAccount = 4,
    NotMicrosoftAccount = 5,
    AccountAlreadyExists = 6,
    ClientRejected = 7,
    InvalidName = 8,
    MailboxNeedsSignIn = 9,
}
