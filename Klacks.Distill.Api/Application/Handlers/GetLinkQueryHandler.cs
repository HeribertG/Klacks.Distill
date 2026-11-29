// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads a link's state through <see cref="LinkedDeviceLinking"/>.
/// </summary>
/// <param name="linking">The link flow</param>
public sealed class GetLinkQueryHandler(LinkedDeviceLinking linking) : IRequestHandler<GetLinkQuery, LinkStatus?>
{
    public Task<LinkStatus?> Handle(GetLinkQuery request, CancellationToken cancellationToken) => linking.GetAsync(request.LinkId);
}
