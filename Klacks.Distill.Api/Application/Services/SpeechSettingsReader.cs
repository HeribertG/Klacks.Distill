// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Reads the speech settings that apply now: the stored row, or the defaults of <see cref="LocalSpeechTarget"/>.
/// </summary>
/// <param name="repository">Reads the single speech settings row</param>
/// <param name="target">Supplies the defaults</param>
public sealed class SpeechSettingsReader(ISpeechSettingsRepository repository, LocalSpeechTarget target) : ISpeechSettingsReader
{
    public async Task<EffectiveSpeechSettings> GetAsync(CancellationToken cancellationToken) =>
        target.Resolve(await repository.FindAsync(cancellationToken));
}
