// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Why a setup playbook hands over to the free AI: an error nobody explains, the same error again and again in one step, a question
/// of the owner, a mail provider no playbook knows, or a rejected password after the owner released the sign-in halt.
/// </summary>
public enum SetupFallbackReason
{
    MissingExplanation = 0,
    Loop = 1,
    Question = 2,
    UnknownProvider = 3,
    SignInHaltPassed = 4,
}
