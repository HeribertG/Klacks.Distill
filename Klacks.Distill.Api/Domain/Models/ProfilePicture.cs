// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The single row of <c>profile_picture</c>: the owner's picture as the JPEG bytes the web UI uploaded, and the time it was stored.
/// One row at most (<see cref="Constants.SingleRowIds.ProfilePicture"/>).
/// </summary>
public class ProfilePicture
{
    public int Id { get; set; }

    public byte[] Content { get; set; } = [];

    public DateTime UpdatedUtc { get; set; }
}
