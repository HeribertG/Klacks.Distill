// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer (202) to a protected change asked for in a restricted session: it was announced, not done.
/// </summary>
/// <param name="EffectiveUtc">From when the session may send it again to have it done</param>
public sealed record AnnouncedChangeResponse(DateTime EffectiveUtc);
