// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A row of <c>approved_private_destination</c>: one address or network in a private range that the owner approved as a destination
/// of the internet mode (a mail server, a model in the own network). <see cref="Network"/> is the network in its canonical form
/// (address and prefix length, a single address with the full length); <see cref="Port"/> narrows the approval to one port (null:
/// every port; an address of the server itself is never covered without one); <see cref="Note"/> is the owner's own label.
/// </summary>
public class ApprovedPrivateDestination
{
    public Guid Id { get; set; }

    [MaxLength(PrivateDestinationLimits.MaxNetworkLength)]
    public string Network { get; set; } = string.Empty;

    public int? Port { get; set; }

    [MaxLength(PrivateDestinationLimits.MaxNoteLength)]
    public string? Note { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
