// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a rejected sign-in did to the count of its mailbox: it was counted, or it was the rejection that halts further tries.
/// </summary>
public enum SignInRejectionOutcome
{
    Counted = 0,
    Halted = 1,
}
