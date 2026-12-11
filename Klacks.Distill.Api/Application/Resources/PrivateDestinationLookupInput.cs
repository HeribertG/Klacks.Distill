// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The text the owner wants to approve: an address, a network in CIDR form or a host name.
/// </summary>
public sealed class PrivateDestinationLookupInput
{
    [Required]
    [MaxLength(PrivateDestinationLimits.MaxDestinationLength)]
    public string? Destination { get; set; }
}
