// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores source accounts and their sync state. Every write commits immediately.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class SourceAccountRepository(DistillDbContext context) : ISourceAccountRepository
{
    public async Task AddAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<SourceAccount?> FindAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.SourceAccounts.AsNoTracking().FirstOrDefaultAsync(account => account.Id == accountId, cancellationToken);

    public async Task<bool> RemoveAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var removed = await context.SourceAccounts
            .Where(account => account.Id == accountId)
            .ExecuteDeleteAsync(cancellationToken);
        return removed > 0;
    }

    public Task<List<SourceAccount>> ListAsync(CancellationToken cancellationToken) =>
        context.SourceAccounts.AsNoTracking().OrderBy(account => account.DisplayName).ToListAsync(cancellationToken);

    public Task<List<SourceAccount>> ListEnabledAsync(CancellationToken cancellationToken) =>
        context.SourceAccounts.AsNoTracking()
            .Where(account => account.IsEnabled)
            .OrderBy(account => account.DisplayName)
            .ToListAsync(cancellationToken);

    public async Task SaveSyncStateAsync(
        Guid accountId, long? uidValidity, long? lastSeenUid, string? error, DateTime syncUtc, CancellationToken cancellationToken)
    {
        await context.SourceAccounts
            .Where(account => account.Id == accountId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.UidValidity, uidValidity)
                    .SetProperty(account => account.LastSeenUid, lastSeenUid)
                    .SetProperty(account => account.LastError, error)
                    .SetProperty(account => account.LastSyncUtc, syncUtc),
                cancellationToken);
    }

    public async Task<bool> SaveRenewedSignInAsync(Guid accountId, string protectedSecret, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId && account.AuthKind == SourceAuthKind.MicrosoftOAuth)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.ProtectedSecret, protectedSecret)
                    .SetProperty(account => account.Host, MicrosoftMailboxDefaults.ImapHost)
                    .SetProperty(account => account.Port, MicrosoftMailboxDefaults.ImapPort)
                    .SetProperty(account => account.UseSsl, true)
                    .SetProperty(account => account.NeedsSignIn, false)
                    .SetProperty(account => account.LastError, (string?)null),
                cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SavePasswordSecretAsync(Guid accountId, string protectedSecret, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId && account.AuthKind == SourceAuthKind.Password)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.ProtectedSecret, protectedSecret), cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveRotatedSecretAsync(
        Guid accountId, string usedProtectedSecret, string protectedSecret, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId && account.ProtectedSecret == usedProtectedSecret)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.ProtectedSecret, protectedSecret), cancellationToken);
        return updated > 0;
    }

    public async Task<bool> MarkNeedsSignInAsync(Guid accountId, string usedProtectedSecret, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId && account.ProtectedSecret == usedProtectedSecret)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.NeedsSignIn, true), cancellationToken);
        return updated > 0;
    }
}
