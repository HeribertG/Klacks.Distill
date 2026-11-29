// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Cancels a link; false when no such link is known.
/// </summary>
/// <param name="LinkId">The link</param>
public sealed record CancelLinkCommand(Guid LinkId) : IRequest<bool>;
