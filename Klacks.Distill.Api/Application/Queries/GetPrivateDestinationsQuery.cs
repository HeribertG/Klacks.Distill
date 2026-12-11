// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Reads the list of approved private destinations, the deployment mode and whether the list is locked.
/// </summary>
public sealed record GetPrivateDestinationsQuery : IRequest<PrivateDestinationsSummary>;
