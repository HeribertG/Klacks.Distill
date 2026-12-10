// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes one entry of the owner's name list after <see cref="SpeechGlossaryInputRule"/>; an unknown id is NotFound. The time is the
/// UTC system time.
/// </summary>
/// <param name="repository">Stores the entries</param>
/// <param name="time">Names the time of the change</param>
public sealed class UpdateSpeechGlossaryEntryCommandHandler(ISpeechGlossaryRepository repository, TimeProvider time)
    : IRequestHandler<UpdateSpeechGlossaryEntryCommand, SpeechGlossaryWriteResult>
{
    public async Task<SpeechGlossaryWriteResult> Handle(UpdateSpeechGlossaryEntryCommand request, CancellationToken cancellationToken)
    {
        var existing = await repository.ListAsync(cancellationToken);
        if (existing.All(entry => entry.Id != request.Id))
        {
            return new SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome.NotFound);
        }

        var refused = SpeechGlossaryInputRule.Check(request.Input, existing, request.Id, out var term, out var mishearings);
        if (refused is { } outcome)
        {
            return new SpeechGlossaryWriteResult(outcome);
        }

        var updated = await repository.UpdateAsync(request.Id, term, mishearings, time.GetUtcNow().UtcDateTime, cancellationToken);
        return updated
            ? new SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome.Saved, new SpeechGlossaryEntrySummary(request.Id, term, mishearings))
            : new SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome.NotFound);
    }
}
