// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The effective polling schedule, read from the database on every call so a change of the owner applies without a restart.
/// </summary>
public interface IPollingScheduleProvider
{
    Task<EffectivePollingSchedule> GetAsync(CancellationToken cancellationToken);
}
