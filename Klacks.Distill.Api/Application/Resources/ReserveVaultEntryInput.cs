// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the extension sends to reserve an entry: the non-secret service key the login belongs to (one of
/// <see cref="VaultServiceKeys.All"/>, checked by the handler).
/// </summary>
public sealed class ReserveVaultEntryInput
{
    [Required]
    [MaxLength(VaultDefaults.ServiceKeyLength)]
    public string ServiceKey { get; set; } = string.Empty;
}
