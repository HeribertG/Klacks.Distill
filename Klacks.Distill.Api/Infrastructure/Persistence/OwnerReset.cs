// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The server reset of every way in (login design §7.1), the same statement as <c>scripts/reset-password.ps1</c>: in one statement the
/// owner row goes (with it the password hash, the authenticator, and by cascading foreign keys the recovery codes, the passkeys, the sessions and the
/// MCP tokens), every lock of the sign-in brake is lifted and one <c>SignInReset</c> row is written to the sign-in log. Mailboxes, notes,
/// providers and settings stay, among them the recipient of the notifications, the AI providers with their addresses and the accounts:
/// a stranger who was signed in may have changed them, so the owner checks them after the new setup. On request the recipient (bot and
/// paired chat) is removed in the same transaction, before the reset row is written, so the alert of the reset never reaches a
/// recipient a stranger set. Unlike design §7.1 the owner row is removed, not emptied, as the existing script does; the next start
/// then asks for the setup again (in the internet mode with a new setup code).
/// </summary>
/// <param name="context">The database of the installation</param>
public sealed class OwnerReset(DistillDbContext context)
{
    /// <summary>Whether an owner exists; changes nothing.</summary>
    /// <param name="cancellationToken">Cancels the query</param>
    public Task<bool> OwnerExistsAsync(CancellationToken cancellationToken) => context.OwnerAccounts.AnyAsync(cancellationToken);

    /// <summary>Removes the owner, lifts every lock and logs the reset, in one statement; on request removes the recipient first.</summary>
    /// <param name="occurredUtc">The time of the reset for the sign-in log</param>
    /// <param name="clearRecipient">True to remove the bot and the paired chat of the notifications too</param>
    /// <param name="cancellationToken">Cancels the statement</param>
    /// <returns>Whether an owner existed before</returns>
    public async Task<bool> ResetAsync(DateTime occurredUtc, bool clearRecipient, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var existed = await OwnerExistsAsync(cancellationToken);
        if (clearRecipient)
        {
            await context.OwnerNotificationSettings.ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(setting => setting.ProtectedBotToken, (string?)null)
                    .SetProperty(setting => setting.BotUserName, (string?)null)
                    .SetProperty(setting => setting.ChatId, (long?)null)
                    .SetProperty(setting => setting.PairedUtc, (DateTime?)null)
                    .SetProperty(setting => setting.ChannelState, OwnerNotificationChannelState.NotConfigured)
                    .SetProperty(setting => setting.UpdatedUtc, occurredUtc),
                cancellationToken);
        }

        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            WITH removed AS (DELETE FROM owner_account RETURNING 1), unlocked AS (DELETE FROM auth_throttle RETURNING 1)
            INSERT INTO sign_in_event (id, occurred_utc, kind, outcome, device_platform, device_browser)
            VALUES ({Guid.NewGuid()}, {occurredUtc}, {(short)SignInEventKind.SignInReset}, {(short)SignInEventOutcome.Succeeded},
                    {(short)DevicePlatform.Unknown}, {(short)DeviceBrowser.Other})
            """,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return existed;
    }
}
