// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the speech settings that apply now: the stored ones, or the defaults of <see cref="LocalSpeechTarget"/> when nothing is
/// stored. The address of the speech service is never part of the answer; it is configured, not chosen.
/// </summary>
/// <param name="repository">Reads the single settings row</param>
/// <param name="target">Supplies the defaults</param>
public sealed class GetSpeechSettingsQueryHandler(ISpeechSettingsRepository repository, LocalSpeechTarget target)
    : IRequestHandler<GetSpeechSettingsQuery, SpeechSettingsSummary>
{
    public async Task<SpeechSettingsSummary> Handle(GetSpeechSettingsQuery request, CancellationToken cancellationToken)
    {
        var settings = target.Resolve(await repository.FindAsync(cancellationToken));
        return new SpeechSettingsSummary(settings.Engine, settings.SpokenReplies, settings.ReplyVoice, settings.AiCorrection);
    }
}
