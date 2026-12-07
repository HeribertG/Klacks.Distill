// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The outcome of a write of the channel setup guide.
/// </summary>
public enum ChannelSetupWriteResult
{
    Done,
    Refused,
    NotChosen,
}
