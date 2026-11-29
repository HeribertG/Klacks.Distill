// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the speech settings. <see cref="SpeechEngine.None"/> without address and key when nothing is stored; the key itself is never
/// part of the answer, only whether one is stored.
/// </summary>
/// <param name="repository">Reads the single settings row</param>
public sealed class GetSpeechSettingsQueryHandler(ISpeechSettingsRepository repository)
    : IRequestHandler<GetSpeechSettingsQuery, SpeechSettingsSummary>
{
    public async Task<SpeechSettingsSummary> Handle(GetSpeechSettingsQuery request, CancellationToken cancellationToken)
    {
        var stored = await repository.FindAsync(cancellationToken);
        return stored is null
            ? new SpeechSettingsSummary(SpeechEngine.None, null, false)
            : new SpeechSettingsSummary(stored.Engine, stored.LocalSttUrl, !string.IsNullOrEmpty(stored.ProtectedApiKey));
    }
}
