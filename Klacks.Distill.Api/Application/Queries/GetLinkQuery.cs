// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Reads a link's state; null when no such link is known.
/// </summary>
/// <param name="LinkId">The link</param>
public sealed record GetLinkQuery(Guid LinkId) : IRequest<LinkStatus?>;
