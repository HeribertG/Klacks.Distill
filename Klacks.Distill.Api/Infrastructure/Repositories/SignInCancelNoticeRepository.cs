// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Reads and confirms the notices of what a sign-in cancelled on the recovery way; they are written by
/// <see cref="PendingSecurityChangeRepository.CancelAllAsync"/> inside the cancel's transaction and end with their session (cascade).
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class SignInCancelNoticeRepository(DistillDbContext context) : ISignInCancelNoticeRepository
{
    public async Task<IReadOnlyList<SignInCancelNotice>> ListAsync(Guid sessionId, CancellationToken cancellationToken) =>
        await context.SignInCancelNotices
            .AsNoTracking()
            .Where(notice => notice.SessionId == sessionId)
            .OrderBy(notice => notice.RequestedUtc)
            .ThenBy(notice => notice.Kind)
            .ToListAsync(cancellationToken);

    public Task<int> AcknowledgeAsync(Guid sessionId, CancellationToken cancellationToken) =>
        context.SignInCancelNotices.Where(notice => notice.SessionId == sessionId).ExecuteDeleteAsync(cancellationToken);
}
