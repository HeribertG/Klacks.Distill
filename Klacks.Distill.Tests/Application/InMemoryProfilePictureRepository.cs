// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Keeps the profile picture in memory and counts the reads, so a test can tell whether a caller looked at it at all.
/// </summary>
internal sealed class InMemoryProfilePictureRepository : IProfilePictureRepository
{
    internal ProfilePicture? Stored { get; set; }

    internal int Reads { get; private set; }

    public Task<ProfilePicture?> FindAsync(CancellationToken cancellationToken)
    {
        Reads++;
        return Task.FromResult(Stored);
    }

    public Task<DateTime?> FindUpdatedUtcAsync(CancellationToken cancellationToken)
    {
        Reads++;
        return Task.FromResult(Stored?.UpdatedUtc);
    }

    public Task SaveAsync(byte[] content, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        Stored = new ProfilePicture { Id = SingleRowIds.ProfilePicture, Content = content, UpdatedUtc = updatedUtc };
        return Task.CompletedTask;
    }

    public Task DeleteAsync(CancellationToken cancellationToken)
    {
        Stored = null;
        return Task.CompletedTask;
    }
}
