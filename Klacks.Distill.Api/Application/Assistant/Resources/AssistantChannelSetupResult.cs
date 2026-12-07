// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The result of get_channel_setup: the state of the channel setup guide, whether an AI is ready, every kind of the channel catalogue,
/// the open kinds in walking order and the display names of the services that come in through a mailbox.
/// </summary>
/// <param name="State">The stored state of the guide</param>
/// <param name="AiReady">A default model exists</param>
/// <param name="Kinds">Every kind of the channel catalogue, in its order</param>
/// <param name="Open">The chosen kinds that are neither skipped nor done, in walking order</param>
/// <param name="MailRouteServices">Display names of the services recognised in a connected mailbox</param>
public sealed record AssistantChannelSetupResult(
    ChannelSetupState State,
    bool AiReady,
    IReadOnlyList<AssistantChannelItem> Kinds,
    IReadOnlyList<SourceKind> Open,
    IReadOnlyList<string> MailRouteServices);
