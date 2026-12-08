// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One encrypted login in <c>vault_entry</c>. The server sees only the service key and the version; <see cref="Version"/> 0 means the
/// entry is reserved and has no ciphertext yet. The string form never shows the nonce or the ciphertext.
/// </summary>
public class VaultEntry
{
    public Guid Id { get; set; }

    [MaxLength(VaultDefaults.ServiceKeyLength)]
    public string ServiceKey { get; set; } = string.Empty;

    public int Version { get; set; }

    public byte[]? Iv { get; set; }

    public byte[]? Ciphertext { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime UpdatedUtc { get; set; }

    public override string ToString() => $"{nameof(VaultEntry)} {ServiceKey}";
}
