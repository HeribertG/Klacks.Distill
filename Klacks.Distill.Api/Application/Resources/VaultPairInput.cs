// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the extension sends to pair: the code the owner typed (any case, with or without the group separator; the handler normalises
/// it) and the name of the browser (trimmed by the handler: one to sixty characters without a control character).
/// </summary>
public sealed class VaultPairInput
{
    [Required]
    [MaxLength(VaultDefaults.PairingCodeInputLength)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [MaxLength(VaultDefaults.DeviceNameLength)]
    public string DeviceName { get; set; } = string.Empty;
}
