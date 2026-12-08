// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The whole vault as the extension reads it: the vault id (present from the first read on), whether a vault password was set, the key
/// version, the key-derivation parameters with the wrapped vault key (all null until a password was set, all present afterwards) and
/// every entry, oldest first. The string form of this record shows the vault id, the state, the key version and the number of entries,
/// never the bytes.
/// </summary>
/// <param name="VaultId">The id the extension binds into every encryption</param>
/// <param name="Initialized">True once a vault password was set</param>
/// <param name="KeyVersion">How often the vault key was wrapped; 0 = never</param>
/// <param name="KdfAlgorithm">The one key derivation the vault allows</param>
/// <param name="KdfIterations">The iteration count of the stored key, or null</param>
/// <param name="KdfSalt">The salt of the stored key, or null</param>
/// <param name="WrapIv">The nonce of the key wrap, or null</param>
/// <param name="WrappedKey">The wrapped vault key, or null</param>
/// <param name="Entries">The entries, reserved ones included</param>
public sealed record DeviceVaultView(
    Guid VaultId,
    bool Initialized,
    int KeyVersion,
    string KdfAlgorithm,
    int? KdfIterations,
    byte[]? KdfSalt,
    byte[]? WrapIv,
    byte[]? WrappedKey,
    IReadOnlyList<DeviceVaultEntry> Entries)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(VaultId)).Append(" = ").Append(VaultId)
            .Append(", ").Append(nameof(Initialized)).Append(" = ").Append(Initialized)
            .Append(", ").Append(nameof(KeyVersion)).Append(" = ").Append(KeyVersion)
            .Append(", ").Append(nameof(Entries)).Append(" = ").Append(Entries.Count);
        return true;
    }
}
