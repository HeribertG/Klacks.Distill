// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One thing a sign-in cancelled on the recovery way (F47), in <c>sign_in_cancel_notice</c>: an announced change, a passkey still in its
/// wait (<see cref="SignInEventKind.PasskeyAdded"/>) or a session signed in with a recovery code that the cancel signed out
/// (<see cref="SignInEventKind.SignIn"/>, <see cref="RequestedUtc"/> = when it signed in, no <see cref="EffectiveUtc"/>). It belongs to
/// the session whose sign-in cancelled, which shows it until the owner confirms it; it ends with that session. Only the kind and the
/// times are kept, never a secret.
/// </summary>
public class SignInCancelNotice
{
    public Guid Id { get; set; }

    public Guid SessionId { get; set; }

    public SignInEventKind Kind { get; set; }

    public DateTime RequestedUtc { get; set; }

    public DateTime? EffectiveUtc { get; set; }

    public DateTime CancelledUtc { get; set; }
}
