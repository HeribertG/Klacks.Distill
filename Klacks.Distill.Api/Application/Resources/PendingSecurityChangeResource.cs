// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One announced protected change as the security page shows it.
/// </summary>
/// <param name="Kind">What was announced, as the sign-in log names it</param>
/// <param name="PasskeyId">The passkey to be removed; null for every other kind</param>
/// <param name="RequestedUtc">When it was announced</param>
/// <param name="EffectiveUtc">From when a restricted session may do it</param>
public sealed record PendingSecurityChangeResource(SignInEventKind Kind, Guid? PasskeyId, DateTime RequestedUtc, DateTime EffectiveUtc);
