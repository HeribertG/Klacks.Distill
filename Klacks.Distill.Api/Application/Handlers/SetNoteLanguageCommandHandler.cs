// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes only the note language of the settings row; the daily budget is left as stored (or unstored). A value that is not a short
/// language code is refused with an exception, nothing is written then.
/// </summary>
/// <param name="repository">Reads and writes the single settings row</param>
/// <param name="options">The configured fallback values, for the effective language before the change</param>
/// <param name="clock">Names the time of the change</param>
public sealed partial class SetNoteLanguageCommandHandler(
    IDistillSettingsRepository repository, IOptions<DistillOptions> options, IDistillClock clock)
    : IRequestHandler<SetNoteLanguageCommand, string>
{
    public async Task<string> Handle(SetNoteLanguageCommand request, CancellationToken cancellationToken)
    {
        if (request.NoteLanguage.Length > FieldLimits.LanguageLength || !LanguageRule().IsMatch(request.NoteLanguage))
        {
            throw new ArgumentException("The note language is not a short language code.", nameof(request));
        }

        var before = EffectiveDistillSettingsRule.Resolve(await repository.FindAsync(cancellationToken), options.Value).NoteLanguage;
        await repository.SaveNoteLanguageAsync(request.NoteLanguage, clock.UtcNow, cancellationToken);
        return before;
    }

    [GeneratedRegex(DistillerDefaults.NoteLanguagePattern, RegexOptions.CultureInvariant)]
    private static partial Regex LanguageRule();
}
