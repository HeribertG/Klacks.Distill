// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the single guide row and its chosen kinds. Every write is saved at once. The first write of the row is an insert; an insert
/// that loses a race against another insert is repeated once as an update. The claim of the self-opening is one conditional update
/// (or the insert of the row), so only one caller gets it; the claim of its one comeback is one conditional update as well. A choice first makes sure the row exists (as not started, a lost insert is
/// fine) and then updates the row before it replaces the choices in the same transaction: the row lock lets two choices at once run one
/// after the other instead of colliding on the chosen kinds.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class ChannelSetupRepository(DistillDbContext context) : IChannelSetupRepository
{
    public async Task<ChannelSetupGuide> FindAsync(CancellationToken cancellationToken)
    {
        var guide = await context.ChannelSetupGuides.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == SingleRowIds.ChannelSetupGuide, cancellationToken)
            ?? new ChannelSetupGuide { Id = SingleRowIds.ChannelSetupGuide, State = ChannelSetupState.NotStarted };
        guide.Choices = await context.ChannelSetupChoices.AsNoTracking().OrderBy(choice => choice.Kind).ToListAsync(cancellationToken);
        return guide;
    }

    public async Task<bool> TryClaimAutoOpenAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var claimed = await context.ChannelSetupGuides
            .Where(row => row.Id == SingleRowIds.ChannelSetupGuide && row.AutoOpenedUtc == null && row.State == ChannelSetupState.NotStarted)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.AutoOpenedUtc, nowUtc)
                    .SetProperty(row => row.State, ChannelSetupState.Choosing)
                    .SetProperty(row => row.UpdatedUtc, nowUtc),
                cancellationToken);
        if (claimed == 1)
        {
            return true;
        }

        if (await context.ChannelSetupGuides.AnyAsync(row => row.Id == SingleRowIds.ChannelSetupGuide, cancellationToken))
        {
            return false;
        }

        return await TryInsertAsync(ChannelSetupState.Choosing, nowUtc, nowUtc, cancellationToken);
    }

    public async Task<bool> TryClaimComebackAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var resumed = await context.ChannelSetupChoices.AnyAsync(cancellationToken) ? ChannelSetupState.Guiding : ChannelSetupState.Choosing;
        return await context.ChannelSetupGuides
            .Where(row => row.Id == SingleRowIds.ChannelSetupGuide
                && row.AutoOpenedUtc != null
                && row.AutoReopenedUtc == null
                && (row.State == ChannelSetupState.Postponed || row.State == ChannelSetupState.Choosing))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.AutoReopenedUtc, nowUtc)
                    .SetProperty(row => row.State, resumed)
                    .SetProperty(row => row.UpdatedUtc, nowUtc),
                cancellationToken) == 1;
    }

    public async Task ChooseAsync(IReadOnlyList<SourceKind> kinds, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (!await context.ChannelSetupGuides.AnyAsync(row => row.Id == SingleRowIds.ChannelSetupGuide, cancellationToken))
        {
            await TryInsertAsync(ChannelSetupState.NotStarted, null, nowUtc, cancellationToken);
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await UpdateStateAsync(ChannelSetupState.Guiding, nowUtc, cancellationToken);
        await context.ChannelSetupChoices.ExecuteDeleteAsync(cancellationToken);
        context.ChannelSetupChoices.AddRange(kinds.Select(kind => new ChannelSetupChoice { Kind = kind, Skipped = false, ChosenUtc = nowUtc }));
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        context.ChangeTracker.Clear();
    }

    public async Task<bool> SkipAsync(SourceKind kind, CancellationToken cancellationToken) =>
        await context.ChannelSetupChoices
            .Where(choice => choice.Kind == kind)
            .ExecuteUpdateAsync(setters => setters.SetProperty(choice => choice.Skipped, true), cancellationToken) == 1;

    public async Task SetStateAsync(ChannelSetupState state, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (await UpdateStateAsync(state, nowUtc, cancellationToken))
        {
            return;
        }

        if (!await TryInsertAsync(state, null, nowUtc, cancellationToken))
        {
            await UpdateStateAsync(state, nowUtc, cancellationToken);
        }
    }

    private async Task<bool> UpdateStateAsync(ChannelSetupState state, DateTime nowUtc, CancellationToken cancellationToken) =>
        await context.ChannelSetupGuides
            .Where(row => row.Id == SingleRowIds.ChannelSetupGuide)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(row => row.State, state).SetProperty(row => row.UpdatedUtc, nowUtc),
                cancellationToken) == 1;

    private async Task<bool> TryInsertAsync(ChannelSetupState state, DateTime? autoOpenedUtc, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var entry = context.ChannelSetupGuides.Add(new ChannelSetupGuide
        {
            Id = SingleRowIds.ChannelSetupGuide, State = state, AutoOpenedUtc = autoOpenedUtc, UpdatedUtc = nowUtc,
        });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            return false;
        }
    }
}
