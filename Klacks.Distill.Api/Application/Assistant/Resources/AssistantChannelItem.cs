// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// One kind of channel as get_channel_setup reports it: flags and a reason code only, never an account name, host or secret.
/// </summary>
/// <param name="Kind">The kind</param>
/// <param name="Available">Whether it can be connected here</param>
/// <param name="Reason">Why not; null when available</param>
/// <param name="Connected">At least one account of the kind exists</param>
/// <param name="Chosen">Chosen in the guide</param>
/// <param name="Skipped">Skipped by the owner</param>
/// <param name="Done">An account of the kind was created since it was chosen</param>
public sealed record AssistantChannelItem(
    SourceKind Kind,
    bool Available,
    ChannelUnavailableReason? Reason,
    bool Connected,
    bool Chosen,
    bool Skipped,
    bool Done);
