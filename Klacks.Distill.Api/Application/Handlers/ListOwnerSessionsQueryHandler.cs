// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists the active sessions as devices, the most recently used first, and marks the one of the request. The session id of a cookie
/// and its hash never leave the repository.
/// </summary>
/// <param name="sessions">Reads the active sessions</param>
/// <param name="time">The moment the expiry is checked against</param>
public sealed class ListOwnerSessionsQueryHandler(IOwnerSessionRepository sessions, TimeProvider time)
    : IRequestHandler<ListOwnerSessionsQuery, IReadOnlyList<OwnerSessionResource>>
{
    public async Task<IReadOnlyList<OwnerSessionResource>> Handle(ListOwnerSessionsQuery request, CancellationToken cancellationToken)
    {
        var active = await sessions.ListActiveAsync(time.GetUtcNow().UtcDateTime, cancellationToken);
        return active
            .Select(session => new OwnerSessionResource(
                session.Id,
                session.DevicePlatform,
                session.DeviceBrowser,
                session.AuthMethod,
                session.CreatedUtc,
                session.LastSeenUtc,
                session.CreatedIp,
                session.Id == request.CurrentSessionId))
            .ToList();
    }
}
