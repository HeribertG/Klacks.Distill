// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Reads the names the name list takes by itself for the AI correction. Only what may reach a model: the sender names of references
/// that pass <c>AiEligible()</c> and whose account is in Distill mode now (<see cref="AiEligibleAccounts.InDistillMode"/>), not sent by
/// a bot, received in the last <see cref="SpeechGlossaryLimits.SenderWindowDays"/> days, the most frequent first; and the display names
/// of the accounts in Distill mode. A name that only a notify-only account or a message excluded from AI carries is never read here.
/// </summary>
/// <param name="context">Database context of the current scope</param>
/// <param name="timeProvider">Names the time from which the window is counted</param>
public sealed class SpeechGlossaryNameSource(DistillDbContext context, TimeProvider timeProvider) : ISpeechGlossaryNameSource
{
    public async Task<IReadOnlyList<string>> ListLocalModelNamesAsync(int maxSenderNames, CancellationToken cancellationToken)
    {
        var limit = Math.Max(maxSenderNames, 0);
        var floorUtc = timeProvider.GetUtcNow().UtcDateTime.AddDays(-SpeechGlossaryLimits.SenderWindowDays);
        var accounts = context.SourceAccounts.AsNoTracking().InDistillMode();
        var senders = await context.MessageRefs.AiEligible().AsNoTracking()
            .Where(message => message.SenderName != string.Empty && !message.SenderIsBot && message.ReceivedUtc > floorUtc)
            .Where(message => accounts.Any(account => account.Id == message.SourceAccountId))
            .GroupBy(message => message.SenderName)
            .Select(group => new { Name = group.Key, Count = group.Count() })
            .OrderByDescending(entry => entry.Count).ThenBy(entry => entry.Name)
            .Take(limit)
            .Select(entry => entry.Name)
            .ToListAsync(cancellationToken);
        var accountNames = await accounts
            .Where(account => account.DisplayName != string.Empty)
            .Select(account => account.DisplayName)
            .Distinct()
            .ToListAsync(cancellationToken);
        return [.. accountNames, .. senders];
    }
}
