// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A protected change as <see cref="Services.RecoveryRestrictionGate"/> sees it.
/// </summary>
/// <param name="RecoveryRestricted">Whether the session of the request is restricted to the recovery way</param>
/// <param name="Kind">The kind of the change, as the sign-in log names it</param>
/// <param name="TargetId">Which passkey; <see cref="Guid.Empty"/> when the change names none</param>
/// <param name="SessionId">The session of the request</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
/// <param name="Method">The method the log row of the change names</param>
public sealed record RestrictedChangeRequest(
    bool RecoveryRestricted, SignInEventKind Kind, Guid TargetId, Guid SessionId, SignInDevice Device, OwnerAuthMethod? Method);
