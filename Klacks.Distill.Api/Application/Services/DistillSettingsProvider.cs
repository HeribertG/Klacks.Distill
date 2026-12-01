// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Merges the stored settings over the configuration and keeps the result for the lifetime of its scope. A language that is not a
/// short language code (stored or configured) is replaced by the default, so nothing else can reach the prompt.
/// </summary>
/// <param name="repository">Reads the stored settings row</param>
/// <param name="options">Configured fallback values</param>
public sealed class DistillSettingsProvider(IDistillSettingsRepository repository, IOptions<DistillOptions> options) : IDistillSettingsProvider
{
    private EffectiveDistillSettings? _settings;

    public async Task<EffectiveDistillSettings> GetAsync(CancellationToken cancellationToken)
    {
        if (_settings is not null)
        {
            return _settings;
        }

        var stored = await repository.FindAsync(cancellationToken);
        _settings = new EffectiveDistillSettings(
            NoteLanguageRule.Resolve(stored?.NoteLanguage ?? options.Value.NoteLanguage),
            stored?.DailyTokenBudget ?? options.Value.DailyTokenBudget,
            stored?.AssistantPseudonymize ?? true);
        return _settings;
    }
}
