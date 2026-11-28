// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum CompleteMicrosoftSignInResult
{
    Completed = 0,
    Pending = 1,
    Declined = 2,
    Expired = 3,
    UnknownSignIn = 4,
    UnknownAccount = 5,
    Failed = 6,
    MailboxRefusedLogin = 7,
    AccountAlreadyExists = 8,
    ClientRejected = 9,
    OpenLinksNotVerified = 10,
}
