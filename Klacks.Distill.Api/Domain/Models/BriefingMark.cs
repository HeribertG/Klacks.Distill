// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The owner's last look at the briefing ("seen" or closed): notes created after <see cref="SeenUtc"/> count as new. The mark only
/// moves forward. One row at most (<see cref="Constants.SingleRowIds.BriefingMark"/>).
/// </summary>
public class BriefingMark
{
    public int Id { get; set; }

    public DateTime SeenUtc { get; set; }
}
