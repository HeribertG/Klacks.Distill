// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Reads the MCP main switch from the database on every call, with no cache, so turning it off takes effect on the next request.
/// </summary>
public interface IMcpSettingsReader
{
    Task<bool> IsEnabledAsync(CancellationToken cancellationToken);
}
