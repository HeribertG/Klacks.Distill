// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the single row that holds the owner's profile picture.
/// </summary>
public interface IProfilePictureRepository
{
    Task<ProfilePicture?> FindAsync(CancellationToken cancellationToken);

    /// <returns>The time the stored picture was saved, without reading its bytes; null when none is stored</returns>
    Task<DateTime?> FindUpdatedUtcAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Inserts or replaces the picture.
    /// </summary>
    /// <param name="content">Checked JPEG bytes</param>
    /// <param name="updatedUtc">Time of the change</param>
    Task SaveAsync(byte[] content, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Removes the picture; nothing happens when none is stored.
    /// </summary>
    Task DeleteAsync(CancellationToken cancellationToken);
}
