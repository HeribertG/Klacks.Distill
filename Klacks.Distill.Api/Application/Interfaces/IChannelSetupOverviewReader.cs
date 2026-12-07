// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface IChannelSetupOverviewReader
{
    Task<ChannelSetupOverview> ReadAsync(CancellationToken cancellationToken);
}
