// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Reserves a vault entry for a service key and returns its server-assigned id.
/// </summary>
/// <param name="Input">The service key of the new entry</param>
public sealed record ReserveVaultEntryCommand(ReserveVaultEntryInput Input) : IRequest<ReserveVaultEntryOutcome>;
