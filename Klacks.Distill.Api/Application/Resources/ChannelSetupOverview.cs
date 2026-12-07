// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer of <c>GET /api/channel-setup</c>: the stored state, whether an AI is ready (a default model exists), whether the guide
/// already opened itself, every kind of the channel catalogue in its order, the open kinds in walking order, and the display names
/// of the services whose notification mails come in through a mailbox.
/// </summary>
/// <param name="State">The stored state of the guide</param>
/// <param name="AiReady">A default model exists</param>
/// <param name="AutoOpened">The guide already opened itself once</param>
/// <param name="Channels">Every kind of the channel catalogue, in its order</param>
/// <param name="Open">The chosen kinds that are neither skipped nor done, in walking order</param>
/// <param name="MailRouteServices">Display names of the services recognised in a connected mailbox</param>
public sealed record ChannelSetupOverview(
    ChannelSetupState State,
    bool AiReady,
    bool AutoOpened,
    IReadOnlyList<ChannelSetupEntry> Channels,
    IReadOnlyList<SourceKind> Open,
    IReadOnlyList<string> MailRouteServices);
