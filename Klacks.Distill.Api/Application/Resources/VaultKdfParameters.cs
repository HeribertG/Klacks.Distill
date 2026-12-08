// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The key-derivation parameters the extension used for the vault password: the algorithm name, the iteration count and the salt. The
/// handler checks them against the allowed range; the server never derives anything from them.
/// </summary>
public sealed class VaultKdfParameters
{
    [Required]
    public string Algorithm { get; set; } = string.Empty;

    public int Iterations { get; set; }

    [Required]
    public byte[] Salt { get; set; } = [];
}
