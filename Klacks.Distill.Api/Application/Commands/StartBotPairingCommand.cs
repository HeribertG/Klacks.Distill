// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Starts a pairing with the owner's bot; the answer is null when no bot is stored.
/// </summary>
public sealed record StartBotPairingCommand : IRequest<BotPairingStart?>;
