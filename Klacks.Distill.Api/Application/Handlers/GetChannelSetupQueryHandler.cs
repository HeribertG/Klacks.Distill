// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Answers the overview of the channel setup guide.
/// </summary>
/// <param name="overview">Builds the overview</param>
public sealed class GetChannelSetupQueryHandler(IChannelSetupOverviewReader overview)
    : IRequestHandler<GetChannelSetupQuery, ChannelSetupOverview>
{
    public Task<ChannelSetupOverview> Handle(GetChannelSetupQuery request, CancellationToken cancellationToken) =>
        overview.ReadAsync(cancellationToken);
}
