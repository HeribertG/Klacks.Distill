// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The changeable parts of an approved private destination: its port and its note. The address stays; another address is a new entry.
/// </summary>
public sealed class PrivateDestinationChangeInput
{
    [Range(PrivateDestinationLimits.MinPort, PrivateDestinationLimits.MaxPort)]
    public int? Port { get; set; }

    [MaxLength(PrivateDestinationLimits.MaxNoteLength)]
    public string? Note { get; set; }
}
