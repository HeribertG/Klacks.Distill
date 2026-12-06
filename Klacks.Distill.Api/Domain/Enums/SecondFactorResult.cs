// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The outcome of a step of the second factor (step-up, authenticator set-up and removal, new recovery codes, the authenticator step of
/// the setup): done; refused for a wrong password or code; locked by the brake; a code was needed and missing; not possible in the
/// current state (no authenticator, or removal in the internet mode); no set-up waits for a code; no owner exists; an owner exists already
/// (setup); the setup code was wrong or is blocked; announced (a restricted session asked for it, it may be done after the wait).
/// </summary>
public enum SecondFactorResult
{
    Done = 0,
    Refused = 1,
    Locked = 2,
    CodeMissing = 3,
    NotPossible = 4,
    NoPendingEnrolment = 5,
    SetupRequired = 6,
    AlreadyExists = 7,
    SetupCodeRefused = 8,
    SetupCodeBlocked = 9,
    Announced = 10,
}