// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Deletes the stored profile picture.
/// </summary>
/// <param name="repository">Removes the single picture row</param>
public sealed class DeleteProfilePictureCommandHandler(IProfilePictureRepository repository) : IRequestHandler<DeleteProfilePictureCommand>
{
    public async Task<Unit> Handle(DeleteProfilePictureCommand request, CancellationToken cancellationToken)
    {
        await repository.DeleteAsync(cancellationToken);
        return Unit.Value;
    }
}
