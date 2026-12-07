// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum SetupOwnerResult
{
    Created = 0,
    AlreadyExists = 1,
    SetupCodeRefused = 2,
    SetupCodeBlocked = 3,
    SecondFactorMissing = 4,
    NoPendingEnrolment = 5,
    TotpRefused = 6,
    PasskeyRefused = 7,
    InvalidPasskeyLabel = 8,
}
