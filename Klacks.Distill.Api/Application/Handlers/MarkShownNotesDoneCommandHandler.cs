// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Marks done the notes of a tab that the owner saw, guarded by the number and the digest he saw and by the list time of those counts. The done time
/// comes from <see cref="TimeProvider"/> (UTC), so the route keeps working with an invalid time zone.
/// While the retention purge is on, notes whose 90 days are over at the list time are left out, as in the list.
/// </summary>
/// <param name="repository">Counts and marks in one snapshot</param>
/// <param name="timeProvider">The done time</param>
/// <param name="options">The purge switch</param>
public sealed class MarkShownNotesDoneCommandHandler(
    INoteStateRepository repository, TimeProvider timeProvider, IOptions<DistillOptions> options)
    : IRequestHandler<MarkShownNotesDoneCommand, MarkShownNotesDoneOutcome>
{
    public Task<MarkShownNotesDoneOutcome> Handle(MarkShownNotesDoneCommand request, CancellationToken cancellationToken) =>
        repository.MarkShownDoneAsync(
            request.Selection, request.State, request.ShownCount, request.ShownDigest, request.ListedAtUtc,
            timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken, options.Value.NotePurgeEnabled);
}
