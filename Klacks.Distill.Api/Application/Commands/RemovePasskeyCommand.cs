// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Removes one passkey of the owner and ends every other signed-in session; from a restricted session the removal is announced first.
/// </summary>
/// <param name="Id">The passkey</param>
/// <param name="SessionId">The session of the request; it stays</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
/// <param name="RecoveryRestricted">Whether the session is restricted to the recovery way</param>
public sealed record RemovePasskeyCommand(Guid Id, Guid SessionId, SignInDevice Device, bool RecoveryRestricted)
    : IRequest<PasskeyOutcome>;
