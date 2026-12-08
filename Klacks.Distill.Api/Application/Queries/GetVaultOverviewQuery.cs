// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Reads the overview of the channel vault for the owner's settings; a read creates no vault.
/// </summary>
public sealed record GetVaultOverviewQuery : IRequest<VaultOverview>;
