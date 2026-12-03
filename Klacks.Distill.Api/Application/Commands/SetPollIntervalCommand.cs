// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Changes only the minutes between two automatic passes and returns the effective interval before the change.
/// </summary>
/// <param name="PollIntervalMinutes">The new interval, inside the polling limits</param>
public sealed record SetPollIntervalCommand(int PollIntervalMinutes) : IRequest<int>;
