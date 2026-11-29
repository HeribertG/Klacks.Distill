// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Checks the uploaded bytes (<see cref="ProfilePictureContent"/>) and stores them as the profile picture. The time of the change is
/// the UTC system time, never the installation clock, so the route keeps working when the configured time zone is invalid.
/// </summary>
/// <param name="repository">Stores the single picture row</param>
/// <param name="time">Names the time of the change</param>
public sealed class SaveProfilePictureCommandHandler(IProfilePictureRepository repository, TimeProvider time)
    : IRequestHandler<SaveProfilePictureCommand, bool>
{
    public async Task<bool> Handle(SaveProfilePictureCommand request, CancellationToken cancellationToken)
    {
        if (!ProfilePictureContent.IsAcceptable(request.Content))
        {
            return false;
        }

        await repository.SaveAsync(request.Content, time.GetUtcNow().UtcDateTime, cancellationToken);
        return true;
    }
}
