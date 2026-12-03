// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the single row that holds the MCP main switch. No row means off.
/// </summary>
public interface IMcpSettingsRepository
{
    /// <summary>Inserts the row or updates it; an insert that loses a race against another insert is repeated once as an update.</summary>
    /// <param name="enabled">Whether external AI tools may use the MCP endpoint</param>
    /// <param name="updatedUtc">The time of the change</param>
    Task SetEnabledAsync(bool enabled, DateTime updatedUtc, CancellationToken cancellationToken);
}
