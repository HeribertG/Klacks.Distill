// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One entry as the extension reads it. A reserved entry has version 0 and neither nonce nor ciphertext; a stored one always has both.
/// The string form of this record shows the id, the service key and the version, never the bytes.
/// </summary>
/// <param name="Id">The server-assigned id of the entry</param>
/// <param name="ServiceKey">The non-secret service key the login belongs to</param>
/// <param name="Version">The stored version; 0 while the entry is only reserved</param>
/// <param name="Iv">The nonce of the ciphertext, or null while reserved</param>
/// <param name="Ciphertext">The ciphertext, or null while reserved</param>
/// <param name="UpdatedUtc">When the entry was last stored</param>
public sealed record DeviceVaultEntry(Guid Id, string ServiceKey, int Version, byte[]? Iv, byte[]? Ciphertext, DateTime UpdatedUtc)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(" = ").Append(Id)
            .Append(", ").Append(nameof(ServiceKey)).Append(" = ").Append(ServiceKey)
            .Append(", ").Append(nameof(Version)).Append(" = ").Append(Version);
        return true;
    }
}
