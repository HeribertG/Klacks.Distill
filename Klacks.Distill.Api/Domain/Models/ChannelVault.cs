// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The single row of <c>channel_vault</c> (<see cref="SingleRowIds.ChannelVault"/>): the vault id the extension binds into every AAD,
/// the key-derivation parameters and the vault key wrapped by the owner's vault password (all null until a browser set the password;
/// <see cref="KeyVersion"/> counts the wraps, 0 = none), and the one waiting pairing code (hash, expiry, wrong attempts). The server can
/// read none of the key material. The string form names the type only.
/// </summary>
public class ChannelVault
{
    public int Id { get; set; }

    public Guid VaultId { get; set; }

    public int KeyVersion { get; set; }

    public int? KdfIterations { get; set; }

    public byte[]? KdfSalt { get; set; }

    public byte[]? WrapIv { get; set; }

    public byte[]? WrappedKey { get; set; }

    [MaxLength(VaultDefaults.TokenHashLength)]
    public string? PairingCodeHash { get; set; }

    public DateTime? PairingCodeExpiresUtc { get; set; }

    public int PairingCodeFailures { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime UpdatedUtc { get; set; }

    public bool IsInitialized => WrappedKey is not null;

    public override string ToString() => nameof(ChannelVault);
}
