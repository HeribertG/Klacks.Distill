// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Polls a pending Discourse authorisation; the answer is null when the attempt is unknown or already ended.
/// </summary>
/// <param name="AttemptId">The attempt id the start answer gave</param>
public sealed record PollDiscourseAuthorisationCommand(Guid AttemptId) : IRequest<DiscourseAuthorisationStatus?>;
