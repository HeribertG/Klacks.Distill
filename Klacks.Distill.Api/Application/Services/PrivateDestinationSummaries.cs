// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Turns a stored approved private destination into what the settings show: a single address without its prefix length.
/// </summary>
public static class PrivateDestinationSummaries
{
    /// <param name="entry">The stored entry</param>
    public static PrivateDestinationSummary Of(ApprovedPrivateDestination entry) =>
        new(
            entry.Id,
            PrivateDestinationRule.TryParse(entry.Network, out var network) ? PrivateDestinationRule.Display(network) : entry.Network,
            entry.Port,
            entry.Note);
}
