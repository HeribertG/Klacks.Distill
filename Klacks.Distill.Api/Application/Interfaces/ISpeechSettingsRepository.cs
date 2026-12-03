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
    /// Inserts the settings row or updates it partially: the engine and the time are always written, the switch and the voice only
    /// when given. A field left out (null) keeps the stored value, and on a new row stays null (never chosen, so the default applies).
    /// </summary>
    /// <param name="engine">The engine that turns speech into text</param>
    /// <param name="spokenReplies">Whether answers are read aloud; null leaves it as it is</param>
    /// <param name="replyVoice">The voice that reads them, one of <see cref="Domain.Constants.SpeechVoiceIds.All"/>; null leaves it as it is</param>
    /// <param name="updatedUtc">Time of the change</param>
    Task SaveAsync(SpeechEngine engine, bool? spokenReplies, string? replyVoice, DateTime updatedUtc, CancellationToken cancellationToken);
}
