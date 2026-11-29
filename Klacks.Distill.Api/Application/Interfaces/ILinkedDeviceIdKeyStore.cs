// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The installation's id key for the helpers (design D11): one random key, created on first use, the same for every helper and
/// every later call, so keyed ids stay stable across accounts and re-links.
/// </summary>
public interface ILinkedDeviceIdKeyStore
{
    Task<byte[]> GetAsync(CancellationToken cancellationToken);
}
