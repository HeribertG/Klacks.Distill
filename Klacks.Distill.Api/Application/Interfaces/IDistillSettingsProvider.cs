// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Effective settings for the current scope. Read from the database once per scope (one pipeline pass, one request), so a pass
/// uses one consistent language and budget; a change applies from the next pass on.
/// </summary>
public interface IDistillSettingsProvider
{
    Task<EffectiveDistillSettings> GetAsync(CancellationToken cancellationToken);
}
