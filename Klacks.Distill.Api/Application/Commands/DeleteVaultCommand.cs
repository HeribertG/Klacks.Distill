// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Deletes every entry and the vault row; paired devices stay and see a new, empty vault.
/// </summary>
public sealed record DeleteVaultCommand : IRequest;
