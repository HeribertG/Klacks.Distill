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
/// </summary>
public sealed class FreshSignInRequirement : IAuthorizationRequirement
{
    public const string PolicyName = "DistillFreshSignIn";
    public const string ResponseHeaderName = "X-Distill-Fresh-Sign-In";
    public const string ResponseHeaderValue = "required";
}
