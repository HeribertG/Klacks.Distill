// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Services.Speech;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the name list: the built-in names with the mishearings of every language merged per term, and the owner's entries.
/// </summary>
/// <param name="repository">Reads the owner's entries</param>
public sealed class GetSpeechGlossaryQueryHandler(ISpeechGlossaryRepository repository)
    : IRequestHandler<GetSpeechGlossaryQuery, SpeechGlossarySummary>
{
    public async Task<SpeechGlossarySummary> Handle(GetSpeechGlossaryQuery request, CancellationToken cancellationToken)
    {
        var builtIn = SpeechGlossaryBuiltIns.All
            .GroupBy(rule => rule.Term, StringComparer.Ordinal)
            .Select(group => new SpeechGlossaryBuiltInSummary(
                group.Key, group.SelectMany(rule => rule.Mishearings).Distinct(StringComparer.OrdinalIgnoreCase).ToList()))
            .OrderBy(entry => entry.Term, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var own = (await repository.ListAsync(cancellationToken))
            .Select(entry => new SpeechGlossaryEntrySummary(entry.Id, entry.Term, entry.Mishearings))
            .ToList();
        return new SpeechGlossarySummary(builtIn, own);
    }
}
