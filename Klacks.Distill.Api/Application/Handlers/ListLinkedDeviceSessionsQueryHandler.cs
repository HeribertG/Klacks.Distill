// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Answers the session list from the supervisor's memory.
/// </summary>
/// <param name="helpers">The supervisor</param>
public sealed class ListLinkedDeviceSessionsQueryHandler(ILinkedDeviceHelpers helpers)
    : IRequestHandler<ListLinkedDeviceSessionsQuery, IReadOnlyList<LinkedDeviceSessionSnapshot>>
{
    public Task<IReadOnlyList<LinkedDeviceSessionSnapshot>> Handle(ListLinkedDeviceSessionsQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(helpers.Snapshot());
}
