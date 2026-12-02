// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Makes sure the single settings row exists, with the database defaults for every other column. Two callers that race both
/// succeed and leave one row.
/// </summary>
internal static class OwnerNotificationSettingRow
{
    /// <param name="context">Database context of the current scope</param>
    /// <param name="nowUtc">Time written to the row when it is created</param>
    internal static Task<int> EnsureAsync(DistillDbContext context, DateTime nowUtc, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"INSERT INTO owner_notification_setting (id, updated_utc) VALUES ({SingleRowIds.OwnerNotificationSetting}, {nowUtc}) ON CONFLICT (id) DO NOTHING",
            cancellationToken);
}
