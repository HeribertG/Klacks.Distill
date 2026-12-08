// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Stores the ciphertext of a vault entry as its next version.
/// </summary>
/// <param name="Id">The id of the entry</param>
/// <param name="Input">The new version, the nonce and the ciphertext</param>
public sealed record StoreVaultEntryCommand(Guid Id, StoreVaultEntryInput Input) : IRequest<StoreVaultEntryResult>;
