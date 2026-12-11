// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One thing the sign-in of this session cancelled on the recovery way (F47).
/// </summary>
/// <param name="Kind">What was cancelled, as the sign-in log names it; <see cref="SignInEventKind.SignIn"/> for a session signed in with a
/// recovery code that was signed out</param>
/// <param name="RequestedUtc">When it was announced (for a signed-out session: when it signed in)</param>
/// <param name="EffectiveUtc">From when it could have been done; null for a signed-out session</param>
/// <param name="CancelledUtc">When the sign-in cancelled it</param>
public sealed record SignInCancelNoticeResource(SignInEventKind Kind, DateTime RequestedUtc, DateTime? EffectiveUtc, DateTime CancelledUtc);
