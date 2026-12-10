// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Adds an entry to the owner's name list after <see cref="SpeechGlossaryInputRule"/>; refused once the list holds
/// <see cref="SpeechGlossaryLimits.MaxOwnEntries"/> entries. The time is the UTC system time.
/// </summary>
/// <param name="repository">Stores the entries</param>
/// <param name="time">Names the time of the change</param>
public sealed class AddSpeechGlossaryEntryCommandHandler(ISpeechGlossaryRepository repository, TimeProvider time)
    : IRequestHandler<AddSpeechGlossaryEntryCommand, SpeechGlossaryWriteResult>
{
    public async Task<SpeechGlossaryWriteResult> Handle(AddSpeechGlossaryEntryCommand request, CancellationToken cancellationToken)
    {
        var existing = await repository.ListAsync(cancellationToken);
        if (existing.Count >= SpeechGlossaryLimits.MaxOwnEntries)
        {
            return new SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome.LimitReached);
        }

        var refused = SpeechGlossaryInputRule.Check(request.Input, existing, null, out var term, out var mishearings);
        if (refused is { } outcome)
        {
            return new SpeechGlossaryWriteResult(outcome);
        }

        var now = time.GetUtcNow().UtcDateTime;
        var entry = new SpeechGlossaryEntry
        {
            Id = Guid.NewGuid(),
            Term = term,
            Mishearings = [.. mishearings],
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        await repository.AddAsync(entry, cancellationToken);
        return new SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome.Saved, new SpeechGlossaryEntrySummary(entry.Id, term, mishearings));
    }
}
