// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authorization;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// The requirement that the session of the request is not restricted to the recovery way (signed in with a recovery code, or with a
/// passkey still in its wait). It guards the changes that would outlast a cancel of that way or that cancel it: the notification
/// recipient, MCP access, AI provider addresses, lifting the locks and the cancel itself. The policy <see cref="PolicyName"/> needs it
/// together with a fresh sign-in; the passkey policy needs it too. A restricted session is answered 403 with
/// <see cref="ResponseHeaderName"/> = <see cref="ResponseHeaderValue"/> (<see cref="FreshSignInResultHandler"/>), never with the
/// fresh-sign-in mark, because no step-up lifts the restriction.
/// </summary>
public sealed class UnrestrictedSessionRequirement : IAuthorizationRequirement
{
    public const string PolicyName = "DistillUnrestrictedFreshSignIn";
    public const string ResponseHeaderName = "X-Distill-Restricted";
    public const string ResponseHeaderValue = "recovery";
}
