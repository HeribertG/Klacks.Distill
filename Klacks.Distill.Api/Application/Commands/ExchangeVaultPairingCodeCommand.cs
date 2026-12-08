// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Exchanges a pairing code for a device token bound to the extension origin of the request.
/// </summary>
/// <param name="Input">The code and the device name the extension sent</param>
/// <param name="Origin">The value of the request's <c>Origin</c> header, or null</param>
public sealed record ExchangeVaultPairingCodeCommand(VaultPairInput Input, string? Origin) : IRequest<ExchangeVaultPairingCodeOutcome>;
