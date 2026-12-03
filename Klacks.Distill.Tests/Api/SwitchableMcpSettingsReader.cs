// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The MCP main switch of the pipeline tests, set by the test; off until a test turns it on, like the stored default.
/// </summary>
internal sealed class SwitchableMcpSettingsReader : IMcpSettingsReader
{
    internal volatile bool Enabled;

    public Task<bool> IsEnabledAsync(CancellationToken cancellationToken) => Task.FromResult(Enabled);
}
