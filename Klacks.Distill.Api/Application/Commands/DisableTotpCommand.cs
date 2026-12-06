// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Removes the authenticator and the recovery codes (local mode only) after checking a current code. A class, not a record, so that no
/// generated ToString can print the code.
/// </summary>
/// <param name="code">The code the app shows</param>
/// <param name="sessionId">The session of the request</param>
/// <param name="device">The device and address of the request, for the sign-in log</param>
/// <param name="recoveryRestricted">Whether the session is restricted to the recovery way: the change is then announced and done only
/// once released</param>
public sealed class DisableTotpCommand(string code, Guid sessionId, SignInDevice device, bool recoveryRestricted) : IRequest<SecondFactorOutcome>
{
    public string Code { get; } = code;

    public Guid SessionId { get; } = sessionId;

    public SignInDevice Device { get; } = device;

    public bool RecoveryRestricted { get; } = recoveryRestricted;
}