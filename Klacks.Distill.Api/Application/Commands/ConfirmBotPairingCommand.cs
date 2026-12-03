// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Confirms the chat the server itself found in the pairing. It carries no value on purpose: the chat comes from the server's own
/// pairing candidate, never from the client.
/// </summary>
public sealed record ConfirmBotPairingCommand : IRequest<ConfirmBotPairingResult>;
