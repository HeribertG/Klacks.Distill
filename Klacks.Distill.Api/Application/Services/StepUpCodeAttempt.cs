// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// One protected change of a signed-in session that is checked under the step-up brake of the session. The string form names the kind
/// only, so a log line that prints it never shows the code.
/// </summary>
/// <param name="SessionId">The session of the request; its step-up counter is the brake</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
/// <param name="Kind">The sign-in log kind of a refused attempt</param>
/// <param name="Code">The typed authenticator code; null when none was sent</param>
/// <param name="CodeNeeded">False only for a step-up in the local mode without an authenticator (the password alone)</param>
/// <param name="OtherSecretRight">An extra check that runs after the brake and before the code, such as the password of a step-up;
/// null when the change needs the code only</param>
public sealed record StepUpCodeAttempt(
    Guid SessionId,
    SignInDevice Device,
    SignInEventKind Kind,
    string? Code,
    bool CodeNeeded = true,
    Func<bool>? OtherSecretRight = null)
{
    public override string ToString() => $"{nameof(StepUpCodeAttempt)} {Kind}";
}