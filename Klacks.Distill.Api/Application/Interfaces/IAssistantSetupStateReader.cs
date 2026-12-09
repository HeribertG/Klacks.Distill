// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Reads the setup line of an assistant turn.
/// </summary>
public interface IAssistantSetupStateReader
{
    /// <returns>The line, or null when the setup needs no lead (a channel is connected and the guide has no open kind)</returns>
    Task<string?> ReadLineAsync(CancellationToken cancellationToken);
}
