// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The open announcement of a protected change after a restricted session asked for it.
/// </summary>
/// <param name="EffectiveUtc">From when the change may be done from a restricted session</param>
/// <param name="Created">True when this request announced it; false when it was announced before</param>
public sealed record AnnouncedSecurityChange(DateTime EffectiveUtc, bool Created);
