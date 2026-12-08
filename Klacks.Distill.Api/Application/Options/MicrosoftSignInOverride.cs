// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Options;

/// <summary>
/// Holds the Microsoft application id the owner entered in the browser ("Erweitert"), for the whole process. It is loaded from the
/// database at the start and replaced on every change, so a new id applies to the next read without a restart. Null means that the
/// configured id applies.
/// </summary>
public sealed class MicrosoftSignInOverride
{
    private volatile string? _clientId;

    public string? ClientId => _clientId;

    /// <summary>
    /// Replaces the own id.
    /// </summary>
    /// <param name="clientId">The own id; null or blank removes it</param>
    public void Set(string? clientId) => _clientId = string.IsNullOrWhiteSpace(clientId) ? null : clientId;
}
