// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the single row that holds the owner's own Microsoft application id. No row means no own id.
/// </summary>
public interface IMicrosoftSignInSettingRepository
{
    /// <summary>Reads the own id; null when the owner entered none.</summary>
    Task<string?> FindClientIdAsync(CancellationToken cancellationToken);

    /// <summary>Inserts the row or updates it; an insert that loses a race against another insert is repeated once as an update.</summary>
    /// <param name="clientId">The own id, already checked against the rule of the options</param>
    /// <param name="updatedUtc">The time of the change</param>
    Task SetClientIdAsync(string clientId, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>Removes the own id; harmless when there is none.</summary>
    Task ClearAsync(CancellationToken cancellationToken);
}
