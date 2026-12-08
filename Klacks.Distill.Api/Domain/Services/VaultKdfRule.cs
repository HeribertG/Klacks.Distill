// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The server's copy of the extension's allow-list for the key derivation: only <see cref="VaultDefaults.KdfAlgorithm"/>, iterations from
/// <see cref="VaultDefaults.MinKdfIterations"/> to <see cref="VaultDefaults.MaxKdfIterations"/> and a salt of exactly
/// <see cref="VaultDefaults.SaltBytes"/> bytes. The server never derives anything; this only keeps a broken or hostile client from storing
/// weak parameters. The real defence is the extension's own check before every derivation.
/// </summary>
public static class VaultKdfRule
{
    /// <param name="algorithm">The algorithm name sent</param>
    /// <param name="iterations">The iteration count sent</param>
    /// <param name="salt">The salt sent</param>
    public static bool IsAllowed(string? algorithm, int iterations, byte[]? salt) =>
        string.Equals(algorithm, VaultDefaults.KdfAlgorithm, StringComparison.Ordinal)
        && iterations is >= VaultDefaults.MinKdfIterations and <= VaultDefaults.MaxKdfIterations
        && salt is { Length: VaultDefaults.SaltBytes };
}
