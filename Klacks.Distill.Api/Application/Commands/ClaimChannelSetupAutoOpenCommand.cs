// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Asks whether the channel setup guide may open itself now.
/// </summary>
/// <param name="AtStart">The page has just started (a new start of Distill), the only moment the guide's one comeback may be claimed</param>
public sealed record ClaimChannelSetupAutoOpenCommand(bool AtStart) : IRequest<ChannelSetupAutoOpenAnswer>;
