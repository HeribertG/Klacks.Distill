// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum OwnerLoginResult
{
    SignedIn = 0,
    WrongPassword = 1,
    Locked = 2,
    SetupRequired = 3,
    SecondFactorMissing = 4,
}
