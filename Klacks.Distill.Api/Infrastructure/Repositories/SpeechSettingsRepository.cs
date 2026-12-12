// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the single speech settings row. A save writes only the fields it was given (the engine and the time always). An insert that
/// loses a race against another insert is repeated once as an update.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class SpeechSettingsRepository(DistillDbContext context) : ISpeechSettingsRepository
{
    public Task<SpeechSetting?> FindAsync(CancellationToken cancellationToken) =>
        context.SpeechSettings.AsNoTracking().FirstOrDefaultAsync(setting => setting.Id == SingleRowIds.SpeechSetting, cancellationToken);

    public async Task SaveAsync(
        SpeechEngine engine, bool? spokenReplies, string? replyVoice, bool? aiCorrection, bool? cleanup, DateTime updatedUtc,
        CancellationToken cancellationToken)
    {
        if (await UpdateAsync(engine, spokenReplies, replyVoice, aiCorrection, cleanup, updatedUtc, cancellationToken))
        {
            return;
        }

        var entry = context.SpeechSettings.Add(new SpeechSetting
        {
            Id = SingleRowIds.SpeechSetting,
            Engine = engine,
            SpokenReplies = spokenReplies,
            ReplyVoice = replyVoice,
            AiCorrection = aiCorrection,
            Cleanup = cleanup,
            UpdatedUtc = updatedUtc,
        });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            await UpdateAsync(engine, spokenReplies, replyVoice, aiCorrection, cleanup, updatedUtc, cancellationToken);
        }
    }

    private async Task<bool> UpdateAsync(
        SpeechEngine engine, bool? spokenReplies, string? replyVoice, bool? aiCorrection, bool? cleanup, DateTime updatedUtc,
        CancellationToken cancellationToken) =>
        await context.SpeechSettings
            .Where(setting => setting.Id == SingleRowIds.SpeechSetting)
            .ExecuteUpdateAsync(
                setters =>
                {
                    setters.SetProperty(setting => setting.Engine, engine);
                    if (spokenReplies is not null)
                    {
                        setters.SetProperty(setting => setting.SpokenReplies, spokenReplies);
                    }

                    if (replyVoice is not null)
                    {
                        setters.SetProperty(setting => setting.ReplyVoice, replyVoice);
                    }

                    if (aiCorrection is not null)
                    {
                        setters.SetProperty(setting => setting.AiCorrection, aiCorrection);
                    }

                    if (cleanup is not null)
                    {
                        setters.SetProperty(setting => setting.Cleanup, cleanup);
                    }

                    setters.SetProperty(setting => setting.UpdatedUtc, updatedUtc);
                },
                cancellationToken) == 1;

    public async Task<bool> UpdateSpokenRepliesAsync(bool spokenReplies, DateTime updatedUtc, CancellationToken cancellationToken) =>
        await context.SpeechSettings
            .Where(setting => setting.Id == SingleRowIds.SpeechSetting)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(setting => setting.SpokenReplies, spokenReplies)
                    .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
                cancellationToken) == 1;

    public async Task<bool> UpdateReplyVoiceAsync(string replyVoice, DateTime updatedUtc, CancellationToken cancellationToken) =>
        await context.SpeechSettings
            .Where(setting => setting.Id == SingleRowIds.SpeechSetting)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(setting => setting.ReplyVoice, replyVoice)
                    .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
                cancellationToken) == 1;
}
