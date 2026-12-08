// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the extension sends to store an entry: the new version (the stored one plus one), the nonce and the ciphertext. The server
/// stores the bytes and can read none of them.
/// </summary>
public sealed class StoreVaultEntryInput
{
    [Range(1, int.MaxValue)]
    public int Version { get; set; }

    [Required]
    public byte[] Iv { get; set; } = [];

    [Required]
    public byte[] Ciphertext { get; set; } = [];
}
