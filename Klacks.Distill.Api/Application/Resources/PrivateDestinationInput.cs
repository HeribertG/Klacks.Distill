// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A new approved private destination: an address or a network in CIDR form (never a host name), an optional port and an optional note.
/// </summary>
public sealed class PrivateDestinationInput
{
    [Required]
    [MaxLength(PrivateDestinationLimits.MaxNetworkLength)]
    public string? Network { get; set; }

    [Range(PrivateDestinationLimits.MinPort, PrivateDestinationLimits.MaxPort)]
    public int? Port { get; set; }

    [MaxLength(PrivateDestinationLimits.MaxNoteLength)]
    public string? Note { get; set; }
}
