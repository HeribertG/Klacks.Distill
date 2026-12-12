// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Holds the single speech settings row in memory, applies a save as a partial update like the real repository and counts the saves, so a handler test sees what was stored without a database.
/// </summary>
internal sealed class FakeSpeechSettingsRepository : ISpeechSettingsRepository
{
    internal SpeechSetting? Stored { get; set; }

    internal int SaveCount { get; private set; }

    public Task<SpeechSetting?> FindAsync(CancellationToken cancellationToken) => Task.FromResult(Stored);

    public Task SaveAsync(
        SpeechEngine engine, bool? spokenReplies, string? replyVoice, bool? aiCorrection, bool? cleanup, DateTime updatedUtc,
        CancellationToken cancellationToken)
    {
        SaveCount++;
        Stored = new SpeechSetting
        {
            Id = 1,
            Engine = engine,
            SpokenReplies = spokenReplies ?? Stored?.SpokenReplies,
            ReplyVoice = replyVoice ?? Stored?.ReplyVoice,
            AiCorrection = aiCorrection ?? Stored?.AiCorrection,
            Cleanup = cleanup ?? Stored?.Cleanup,
            UpdatedUtc = updatedUtc,
        };
        return Task.CompletedTask;
    }

    public Task<bool> UpdateSpokenRepliesAsync(bool spokenReplies, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        if (Stored is null)
        {
            return Task.FromResult(false);
        }

        SaveCount++;
        Stored.SpokenReplies = spokenReplies;
        Stored.UpdatedUtc = updatedUtc;
        return Task.FromResult(true);
    }

    public Task<bool> UpdateReplyVoiceAsync(string replyVoice, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        if (Stored is null)
        {
            return Task.FromResult(false);
        }

        SaveCount++;
        Stored.ReplyVoice = replyVoice;
        Stored.UpdatedUtc = updatedUtc;
        return Task.FromResult(true);
    }
}
