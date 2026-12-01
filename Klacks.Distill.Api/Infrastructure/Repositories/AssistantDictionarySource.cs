// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Reads the values the local masking dictionary is built from: the distinct sender names and addresses of the references and the user
/// names and hosts of the accounts. It must hold every sender the read repository can hand to a model, so it follows the read side:
/// all references (also those excluded from AI or of an account in notify-only mode, so such a name typed by the owner is masked
/// too) that were received inside the retention period, that still have a live note, or that are failed or bulk. While the retention
/// purge is off, the read repository shows every note, so then no reference is left out. The values only replace text on this machine
/// and are never sent to a model.
/// </summary>
/// <param name="context">Database context of the current scope</param>
/// <param name="options">Tells whether the retention purge is on, which decides whether an expired note is still shown</param>
/// <param name="timeProvider">Names the time from which the retention period is counted</param>
public sealed class AssistantDictionarySource(DistillDbContext context, IOptions<DistillOptions> options, TimeProvider timeProvider)
    : IAssistantDictionarySource
{
    public async Task<AssistantDictionaryValues> ListDictionaryValuesAsync(int maxNames, CancellationToken cancellationToken)
    {
        var limit = Math.Max(maxNames, 0);
        var references = context.MessageRefs.AsNoTracking();
        if (options.Value.NotePurgeEnabled)
        {
            var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
            var floorUtc = RetentionFloor.Of(nowUtc, PipelineDefaults.NoteRetentionDays);
            var liveNoteReferences = context.MessageNotes.AsNoTracking().Where(NoteExpiry.NotExpiredAt(nowUtc)).Select(note => note.MessageRefId);
            references = references.Where(message =>
                message.ReceivedUtc > floorUtc
                || message.State == ProcessingState.Failed
                || message.State == ProcessingState.Bulk
                || liveNoteReferences.Contains(message.Id));
        }

        var names = await references
            .Where(message => message.SenderName != string.Empty)
            .GroupBy(message => message.SenderName)
            .Select(group => new { Value = group.Key, Newest = group.Max(message => message.ReceivedUtc) })
            .OrderByDescending(entry => entry.Newest).ThenBy(entry => entry.Value)
            .Take(limit)
            .Select(entry => entry.Value)
            .ToListAsync(cancellationToken);
        var addresses = await references
            .Where(message => message.SenderAddress != string.Empty)
            .GroupBy(message => message.SenderAddress)
            .Select(group => new { Value = group.Key, Newest = group.Max(message => message.ReceivedUtc) })
            .OrderByDescending(entry => entry.Newest).ThenBy(entry => entry.Value)
            .Take(limit)
            .Select(entry => entry.Value)
            .ToListAsync(cancellationToken);
        var userNames = await context.SourceAccounts.AsNoTracking()
            .Where(account => account.UserName != string.Empty)
            .Select(account => account.UserName).Distinct()
            .ToListAsync(cancellationToken);
        var hosts = await context.SourceAccounts.AsNoTracking()
            .Where(account => account.Host != string.Empty)
            .Select(account => account.Host).Distinct()
            .ToListAsync(cancellationToken);
        var displayNames = await context.SourceAccounts.AsNoTracking()
            .Where(account => account.DisplayName != string.Empty)
            .Select(account => account.DisplayName).Distinct()
            .ToListAsync(cancellationToken);
        return new AssistantDictionaryValues(names, addresses, userNames, hosts, displayNames);
    }
}
