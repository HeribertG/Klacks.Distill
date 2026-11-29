// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the single row that holds the speech settings.
/// </summary>
public interface ISpeechSettingsRepository
{
    Task<SpeechSetting?> FindAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Inserts or replaces the settings row.
    /// </summary>
    /// <param name="engine">The engine that turns speech into text</param>
    /// <param name="localSttUrl">Normalised address of the local speech service; null for none</param>
    /// <param name="protectedApiKey">The access key, already encrypted; null for none</param>
    /// <param name="updatedUtc">Time of the change</param>
    Task SaveAsync(SpeechEngine engine, string? localSttUrl, string? protectedApiKey, DateTime updatedUtc, CancellationToken cancellationToken);
}
