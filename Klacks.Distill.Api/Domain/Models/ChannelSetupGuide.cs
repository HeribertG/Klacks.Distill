// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The single row of <c>channel_setup_guide</c> (<see cref="Constants.SingleRowIds.ChannelSetupGuide"/>): the state of the guide that
/// leads the owner through connecting channels, when it opened itself (at most once per installation) and when it came back once by
/// itself after it was closed without an answer (<see cref="AutoReopenedUtc"/>, null while it never came back). No row means
/// <see cref="ChannelSetupState.NotStarted"/>, never opened. <see cref="Choices"/> is filled by the repository from
/// <c>channel_setup_choice</c>; it is not mapped as a navigation.
/// </summary>
public class ChannelSetupGuide
{
    public int Id { get; set; }

    public ChannelSetupState State { get; set; }

    public DateTime? AutoOpenedUtc { get; set; }

    public DateTime? AutoReopenedUtc { get; set; }

    public DateTime UpdatedUtc { get; set; }

    public IReadOnlyList<ChannelSetupChoice> Choices { get; set; } = [];
}
