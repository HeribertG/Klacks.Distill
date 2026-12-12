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
    /// Inserts the settings row or updates it partially: the engine and the time are always written, the switches and the voice only
    /// when given. A field left out (null) keeps the stored value, and on a new row stays null (never chosen, so the default applies).
    /// </summary>
    /// <param name="engine">The engine that turns speech into text</param>
    /// <param name="spokenReplies">Whether answers are read aloud; null leaves it as it is</param>
    /// <param name="replyVoice">The voice that reads them, one of <see cref="Domain.Constants.SpeechVoiceIds.All"/>; null leaves it as it is</param>
    /// <param name="aiCorrection">Whether the recognised text of the assistant bar is corrected by the default model; null leaves it as it is</param>
    /// <param name="cleanup">Whether the recognised German text of the assistant bar is cleaned by the local cleanup service; null leaves it as it is</param>
    /// <param name="updatedUtc">Time of the change</param>
    Task SaveAsync(
        SpeechEngine engine, bool? spokenReplies, string? replyVoice, bool? aiCorrection, bool? cleanup, DateTime updatedUtc,
        CancellationToken cancellationToken);

    /// <summary>
    /// Changes the switch for spoken replies only, when a row is stored. Returns false when there is none (nothing is written then).
    /// </summary>
    Task<bool> UpdateSpokenRepliesAsync(bool spokenReplies, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the reply voice only, when a row is stored. Returns false when there is none (nothing is written then).
    /// </summary>
    Task<bool> UpdateReplyVoiceAsync(string replyVoice, DateTime updatedUtc, CancellationToken cancellationToken);
}
