// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Lists the signed-in devices (the active sessions) of the owner.
/// </summary>
/// <param name="CurrentSessionId">The session of the request, marked as the current device</param>
public sealed record ListOwnerSessionsQuery(Guid CurrentSessionId) : IRequest<IReadOnlyList<OwnerSessionResource>>;
