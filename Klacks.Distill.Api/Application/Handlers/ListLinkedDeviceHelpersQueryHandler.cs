// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Answers the helper list from the supervisor.
/// </summary>
/// <param name="helpers">The supervisor</param>
public sealed class ListLinkedDeviceHelpersQueryHandler(ILinkedDeviceHelpers helpers)
    : IRequestHandler<ListLinkedDeviceHelpersQuery, IReadOnlyList<LinkedDeviceHelperInfo>>
{
    public Task<IReadOnlyList<LinkedDeviceHelperInfo>> Handle(ListLinkedDeviceHelpersQuery request, CancellationToken cancellationToken) =>
        helpers.ListHelpersAsync(cancellationToken);
}
