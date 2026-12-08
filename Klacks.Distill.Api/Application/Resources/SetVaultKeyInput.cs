// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the extension sends to set or change the vault password: the key version it saw, the key-derivation parameters, and the vault
/// key wrapped by the derived key with the nonce of that wrap. The server stores these bytes and can read none of them.
/// </summary>
public sealed class SetVaultKeyInput
{
    [Range(0, int.MaxValue)]
    public int ExpectedKeyVersion { get; set; }

    [Required]
    public VaultKdfParameters Kdf { get; set; } = new();

    [Required]
    public byte[] WrapIv { get; set; } = [];

    [Required]
    public byte[] WrappedKey { get; set; } = [];
}
