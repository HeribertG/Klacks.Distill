// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Confirms the chat the server itself found in the pairing. It carries no value on purpose: the chat comes from the server's own
/// pairing candidate, never from the client.
/// </summary>
/// <param name="Device">The device and address of the request (read by the server, for the sign-in log and the alert to a replaced recipient)</param>
public sealed record ConfirmBotPairingCommand(SignInDevice Device) : IRequest<ConfirmBotPairingResult>;
