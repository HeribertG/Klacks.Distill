// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the single row that holds the installation's protected id key.
/// </summary>
public interface ILinkedDeviceKeyRepository
{
    Task<string?> FindProtectedKeyAsync(CancellationToken cancellationToken);

    /// <returns>False when the row exists already (also when a racing caller stored it first); nothing is written then</returns>
    Task<bool> TryAddAsync(string protectedKey, DateTime createdUtc, CancellationToken cancellationToken);
}
