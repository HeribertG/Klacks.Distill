// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Starts an authenticator set-up for the session of the request: a new secret that waits for its confirming code. A class, not a
/// record, so that no generated ToString can print the code.
/// </summary>
/// <param name="sessionId">The session of the request; the set-up is bound to it</param>
/// <param name="sessionAuthMethod">How the session was opened; a recovery-code session needs no code from the old app</param>
/// <param name="currentCode">A current code of the authenticator in use, needed to replace it; null when none is set up</param>
/// <param name="device">The device and address of the request, for the sign-in log</param>
/// <param name="recoveryRestricted">Whether the session is restricted to the recovery way: the change is then announced and done only
/// once released</param>
public sealed class StartTotpEnrolmentCommand(Guid sessionId, OwnerAuthMethod sessionAuthMethod, string? currentCode, SignInDevice device, bool recoveryRestricted)
    : IRequest<SecondFactorOutcome>
{
    public Guid SessionId { get; } = sessionId;

    public OwnerAuthMethod SessionAuthMethod { get; } = sessionAuthMethod;

    public string? CurrentCode { get; } = currentCode;

    public SignInDevice Device { get; } = device;

    public bool RecoveryRestricted { get; } = recoveryRestricted;
}