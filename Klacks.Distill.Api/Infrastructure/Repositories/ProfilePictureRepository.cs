// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the single profile picture row. An insert that loses a race against another insert is repeated once as an update.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class ProfilePictureRepository(DistillDbContext context) : IProfilePictureRepository
{
    public Task<ProfilePicture?> FindAsync(CancellationToken cancellationToken) =>
        context.ProfilePictures.AsNoTracking().FirstOrDefaultAsync(picture => picture.Id == SingleRowIds.ProfilePicture, cancellationToken);

    public Task<DateTime?> FindUpdatedUtcAsync(CancellationToken cancellationToken) =>
        context.ProfilePictures.AsNoTracking()
            .Where(picture => picture.Id == SingleRowIds.ProfilePicture)
            .Select(picture => (DateTime?)picture.UpdatedUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task SaveAsync(byte[] content, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        if (await UpdateAsync(content, updatedUtc, cancellationToken))
        {
            return;
        }

        var entry = context.ProfilePictures.Add(new ProfilePicture
        {
            Id = SingleRowIds.ProfilePicture, Content = content, UpdatedUtc = updatedUtc,
        });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            await UpdateAsync(content, updatedUtc, cancellationToken);
        }
    }

    public Task DeleteAsync(CancellationToken cancellationToken) =>
        context.ProfilePictures.Where(picture => picture.Id == SingleRowIds.ProfilePicture).ExecuteDeleteAsync(cancellationToken);

    private async Task<bool> UpdateAsync(byte[] content, DateTime updatedUtc, CancellationToken cancellationToken) =>
        await context.ProfilePictures
            .Where(picture => picture.Id == SingleRowIds.ProfilePicture)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(picture => picture.Content, content)
                    .SetProperty(picture => picture.UpdatedUtc, updatedUtc),
                cancellationToken) == 1;
}
