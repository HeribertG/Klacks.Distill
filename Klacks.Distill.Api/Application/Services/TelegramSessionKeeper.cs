// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Stores a Telegram session the library rotated during a connection (design 7.2 "Session rotation", decision D14): only when the bytes
/// changed, protected together with the unchanged api_hash and authorization id (a rotation is the same authorization), never over <see cref="FieldLimits.MaxProtectedSecretLength"/> (refused
/// without a write, logged by length only), with <see cref="ISourceAccountRepository.SaveRotatedSecretAsync"/> conditional on the
/// protected secret the connection started from (a renewal meanwhile wins), and without the caller's token, so a cancelled pass still
/// keeps it. It never changes the account object it is handed: on success it returns the new protected secret, so that a later
/// conditional write of the same caller can match it. Log lines carry the account id and a length only, never bytes.
/// </summary>
/// <param name="accounts">The conditional secret write</param>
/// <param name="protector">Protects the new stored secret</param>
/// <param name="logger">Logs a write that did not happen</param>
public sealed class TelegramSessionKeeper(ISourceAccountRepository accounts, ISecretProtector protector, ILogger<TelegramSessionKeeper> logger)
{
    /// <param name="account">The account as the caller read it; its protected secret is the condition of the write</param>
    /// <param name="used">The stored secret the connection was opened with</param>
    /// <param name="latestSession">The newest session the library saved, null while it saved none</param>
    /// <returns>The protected secret now stored when a changed session was stored, null otherwise</returns>
    public async Task<string?> SaveAsync(SourceAccount account, TelegramStoredSecret used, byte[]? latestSession)
    {
        if (latestSession is not { Length: > 0 } || latestSession.AsSpan().SequenceEqual(used.Session))
        {
            return null;
        }

        var protectedSecret = protector.Protect(used.WithSession(latestSession).Serialize());
        if (protectedSecret.Length > FieldLimits.MaxProtectedSecretLength)
        {
            logger.LogError(
                "The rotated Telegram session of source account {AccountId} has {Length} protected characters, over the limit; it was not stored",
                account.Id,
                protectedSecret.Length);
            return null;
        }

        if (await accounts.SaveRotatedSecretAsync(account.Id, account.ProtectedSecret, protectedSecret, CancellationToken.None))
        {
            return protectedSecret;
        }

        logger.LogWarning("The rotated Telegram session of source account {AccountId} was not stored: the secret changed meanwhile", account.Id);
        return null;
    }
}
