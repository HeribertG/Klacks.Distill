// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Reads the values the local masking dictionary is built from: the distinct sender names and addresses of every reference received
/// inside the retention period (also those excluded from AI or of an account in notify-only mode, so such a name typed by the owner
/// is masked too), and the user names and hosts of the accounts. The retention bound holds even when the purge is switched off. The
/// values only replace text on this machine and are never sent to a model.
/// </summary>
/// <param name="context">Database context of the current scope</param>
/// <param name="timeProvider">Names the time from which the retention period is counted</param>
public sealed class AssistantDictionarySource(DistillDbContext context, TimeProvider timeProvider) : IAssistantDictionarySource
{
    public async Task<AssistantDictionaryValues> ListDictionaryValuesAsync(int maxNames, CancellationToken cancellationToken)
    {
        var limit = Math.Max(maxNames, 0);
        var floorUtc = RetentionFloor.Of(timeProvider.GetUtcNow().UtcDateTime, PipelineDefaults.NoteRetentionDays);
        var names = await context.MessageRefs.AsNoTracking()
            .Where(message => message.SenderName != string.Empty && message.ReceivedUtc > floorUtc)
            .GroupBy(message => message.SenderName)
            .Select(group => new { Value = group.Key, Newest = group.Max(message => message.ReceivedUtc) })
            .OrderByDescending(entry => entry.Newest).ThenBy(entry => entry.Value)
            .Take(limit)
            .Select(entry => entry.Value)
            .ToListAsync(cancellationToken);
        var addresses = await context.MessageRefs.AsNoTracking()
            .Where(message => message.SenderAddress != string.Empty && message.ReceivedUtc > floorUtc)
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
        return new AssistantDictionaryValues(names, addresses, userNames, hosts);
    }
}
