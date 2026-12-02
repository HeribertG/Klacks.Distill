// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Cancels a pending Discourse authorisation; an unknown attempt is ignored.
/// </summary>
/// <param name="AttemptId">The attempt id the start answer gave</param>
public sealed record CancelDiscourseAuthorisationCommand(Guid AttemptId) : IRequest;
