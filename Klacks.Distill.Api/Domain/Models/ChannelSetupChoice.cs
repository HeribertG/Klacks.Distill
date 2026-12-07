// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One kind the owner chose in the channel setup guide (one row per kind): when it was chosen (an account of the kind created at or
/// after that moment makes it done) and whether he skipped it (then no reminder names it).
/// </summary>
public class ChannelSetupChoice
{
    public SourceKind Kind { get; set; }

    public bool Skipped { get; set; }

    public DateTime ChosenUtc { get; set; }
}
