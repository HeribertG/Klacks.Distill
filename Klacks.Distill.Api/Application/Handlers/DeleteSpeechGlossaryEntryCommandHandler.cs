// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Removes one entry of the owner's name list; false when there is no such entry.
/// </summary>
/// <param name="repository">Stores the entries</param>
public sealed class DeleteSpeechGlossaryEntryCommandHandler(ISpeechGlossaryRepository repository)
    : IRequestHandler<DeleteSpeechGlossaryEntryCommand, bool>
{
    public Task<bool> Handle(DeleteSpeechGlossaryEntryCommand request, CancellationToken cancellationToken) =>
        repository.DeleteAsync(request.Id, cancellationToken);
}
