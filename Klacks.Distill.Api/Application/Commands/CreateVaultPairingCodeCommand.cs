// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Creates the one-time pairing code of the channel vault and returns it once; a new code replaces the waiting one.
/// </summary>
public sealed record CreateVaultPairingCodeCommand : IRequest<VaultPairingCodeCreated>;
