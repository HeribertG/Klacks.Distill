// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Reads what the owner typed before an approval: an address or network is checked as it is, a host name is resolved once and
/// each of its addresses is checked. Nothing is stored and no connection is opened.
/// </summary>
/// <param name="Input">The address, network or host name</param>
public sealed record LookUpPrivateDestinationQuery(PrivateDestinationLookupInput Input) : IRequest<PrivateDestinationLookupResult>;
