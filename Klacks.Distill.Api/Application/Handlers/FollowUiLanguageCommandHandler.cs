// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Makes the note language follow the UI language (owner decision 2026-12-10: notes in the owner's language). The write happens only
/// while the owner has not chosen a note language himself (through the assistant or a changed language in the settings); notes already
/// written stay as they are. A value that is not a short language code is refused with an exception, nothing is written then.
/// </summary>
/// <param name="repository">Writes the note language unless it is the owner's own choice</param>
/// <param name="clock">Names the time of the change</param>
public sealed partial class FollowUiLanguageCommandHandler(IDistillSettingsRepository repository, IDistillClock clock)
    : IRequestHandler<FollowUiLanguageCommand, bool>
{
    public Task<bool> Handle(FollowUiLanguageCommand request, CancellationToken cancellationToken)
    {
        if (request.UiLanguage.Length > FieldLimits.LanguageLength || !LanguageRule().IsMatch(request.UiLanguage))
        {
            throw new ArgumentException("The UI language is not a short language code.", nameof(request));
        }

        return repository.FollowUiLanguageAsync(request.UiLanguage, clock.UtcNow, cancellationToken);
    }

    [GeneratedRegex(DistillerDefaults.NoteLanguagePattern, RegexOptions.CultureInvariant)]
    private static partial Regex LanguageRule();
}
