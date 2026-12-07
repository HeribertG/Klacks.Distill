// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The stored state of the channel setup guide. Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum ChannelSetupState
{
    NotStarted = 0,
    Choosing = 1,
    Guiding = 2,
    Postponed = 3,
    Finished = 4,
}
