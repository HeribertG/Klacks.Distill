// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.AspNetCore.Authorization;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// The requirement of the policy <see cref="PolicyName"/>: the session of the request was signed in at most
/// <see cref="OwnerSessionDefaults.FreshMinutes"/> minutes ago (<see cref="OwnerSession.IsFresh"/>; a later delivery adds the step-up,
/// which renews the same time). Extension point of the login design (section 4.1): no route uses the policy yet, because the step-up
/// arrives with TOTP (L4) and passkeys (L6); until then the only way to become fresh would be a new sign-in. The routes that are to
/// require it are listed in <c>docs/api.md</c> ("Freshness").
/// </summary>
public sealed class FreshSignInRequirement : IAuthorizationRequirement
{
    public const string PolicyName = "DistillFreshSignIn";
}
