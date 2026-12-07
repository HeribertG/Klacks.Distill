// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.ChannelSetup;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface IChannelAvailabilityReader
{
    Task<IReadOnlyDictionary<SourceKind, ChannelAvailability>> ReadAsync(CancellationToken cancellationToken);
}
