// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.AspNetCore.Authorization;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// The requirement of the policy <see cref="PolicyName"/>: the session of the request was signed in at most
/// <see cref="OwnerSessionDefaults.FreshMinutes"/> minutes ago (<see cref="OwnerSession.IsFresh"/>), or renewed it since by the step-up
/// (<c>POST /api/session/step-up</c>, login design §4.1). The routes that require it are listed in <c>docs/api.md</c> ("Freshness"). A
/// signed-in request that fails it is answered 403 with <see cref="ResponseHeaderName"/> (<see cref="FreshSignInResultHandler"/>).
/// The stricter policy <see cref="PasskeyPolicyName"/> (<see cref="PasskeyOnly"/>) needs a passkey that proved the owner in this
/// session within the same time (a passkey sign-in or a passkey step-up, never a password, an authenticator or a recovery code); its 403
/// carries <see cref="PasskeyHeaderValue"/>, so the UI asks for the passkey only.
/// </summary>
/// <param name="passkeyOnly">True for the passkey-only freshness</param>
public sealed class FreshSignInRequirement(bool passkeyOnly = false) : IAuthorizationRequirement
{
    public const string PolicyName = "DistillFreshSignIn";
    public const string PasskeyPolicyName = "DistillFreshPasskey";
    public const string ResponseHeaderName = "X-Distill-Fresh-Sign-In";
    public const string ResponseHeaderValue = "required";
    public const string PasskeyHeaderValue = "passkey";

    public bool PasskeyOnly { get; } = passkeyOnly;

    /// <summary>The value of <see cref="ResponseHeaderName"/> when this requirement fails.</summary>
    public string HeaderValue => PasskeyOnly ? PasskeyHeaderValue : ResponseHeaderValue;
}
