// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authorization;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// The requirement that the session of the request is not restricted to the recovery way (signed in with a recovery code, or with a
/// passkey still in its wait). It guards the changes that would outlast a cancel of that way or that cancel it: the notification
/// recipient, MCP access, AI provider addresses, lifting the locks and the cancel itself. The policy <see cref="PolicyName"/> needs it
/// together with a fresh sign-in; the passkey policy needs it too. The policy <see cref="SessionPolicyName"/> needs it alone (owner
/// decision 2026-12-06): it guards what a stranger on the recovery way could destroy or redirect without a step-up being sensible,
/// such as deleting a source account, an AI provider or model, an MCP token, the assistant history or the profile picture, replacing an
/// account password, a processing mode or a token, renewing the sign-in of an existing account (Microsoft also for the open
/// links, Telegram, Discourse, Misskey, a linked-device re-link), ending a linked device, the alert language and the name of a passkey. Normal work
/// (notes, display names, icons) stays open; <c>UnrestrictedRouteGuardTests</c> keeps every other write route on a justified list. A restricted session is answered 403 with
/// <see cref="ResponseHeaderName"/> = <see cref="ResponseHeaderValue"/> (<see cref="FreshSignInResultHandler"/>), never with the
/// fresh-sign-in mark, because no step-up lifts the restriction.
/// </summary>
public sealed class UnrestrictedSessionRequirement : IAuthorizationRequirement
{
    public const string PolicyName = "DistillUnrestrictedFreshSignIn";
    public const string SessionPolicyName = "DistillUnrestrictedSession";
    public const string ResponseHeaderName = "X-Distill-Restricted";
    public const string ResponseHeaderValue = "recovery";
}
