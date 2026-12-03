// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// Proves a Misskey token with one request of the read-only client: the notification list with <see cref="MisskeyDefaults.ProbeLimit"/>
/// item, no bounds and <c>markAsRead: false</c> (200 ok, 401 refused, 403 missing permission, 429 rate limited with its seconds,
/// anything else unavailable), and the chat history of one partner (true only for a readable answer). No owner id is known yet, so
/// none is passed; the items are not used.
/// </summary>
/// <param name="client">The read-only Misskey client</param>
public sealed class MisskeyTokenProbe(MisskeyApiClient client) : IMisskeyTokenProbe
{
    public async Task<MisskeyTokenProbeAnswer> ProbeAsync(Guid accountId, string host, string token, CancellationToken cancellationToken)
    {
        var result = await client.ListAsync(
            accountId, host, token, sinceId: null, untilId: null, limit: MisskeyDefaults.ProbeLimit, ownUserId: string.Empty,
            cancellationToken);
        return result.Kind switch
        {
            NetworkCallKind.Ok => new MisskeyTokenProbeAnswer(MisskeyTokenProbeResult.Ok),
            NetworkCallKind.SignInRequired => new MisskeyTokenProbeAnswer(MisskeyTokenProbeResult.Refused),
            NetworkCallKind.Forbidden => new MisskeyTokenProbeAnswer(MisskeyTokenProbeResult.MissingPermission),
            NetworkCallKind.RateLimited => new MisskeyTokenProbeAnswer(MisskeyTokenProbeResult.RateLimited, result.RetryAfterSeconds),
            _ => new MisskeyTokenProbeAnswer(MisskeyTokenProbeResult.Unavailable),
        };
    }

    public async Task<bool> ChatProbeAsync(Guid accountId, string host, string token, CancellationToken cancellationToken)
    {
        var result = await client.ChatHistoryAsync(
            accountId, host, token, limit: MisskeyDefaults.ProbeLimit, ownUserId: string.Empty, cancellationToken);
        return result.IsOk;
    }
}
