// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What a Telegram connection is opened with. A class, not a record, so its text form never shows the api_hash or the session.
/// </summary>
/// <param name="pacingKey">The account id, or the sign-in id while signing in</param>
/// <param name="apiId">The user's own api_id</param>
/// <param name="apiHash">The user's own api_hash</param>
/// <param name="session">The stored session, null for a new sign-in</param>
/// <param name="purpose">Selects the read-only allow-list</param>
/// <param name="readMode">How much of a message's text may leave the mapper: <see cref="NotificationReadMode.Text"/> (the capped body,
/// only for an account whose owner switched AI on), <see cref="NotificationReadMode.Preview"/> or <see cref="NotificationReadMode.None"/></param>
/// <param name="selfUserId">The account's own Telegram user id (0 while signing in), which decides "his own" and "mentions him"</param>
public sealed class TelegramConnectionRequest(
    Guid pacingKey, int apiId, string apiHash, byte[]? session, TelegramConnectionPurpose purpose, NotificationReadMode readMode, long selfUserId)
{
    public long SelfUserId { get; } = selfUserId;

    public Guid PacingKey { get; } = pacingKey;

    public int ApiId { get; } = apiId;

    public string ApiHash { get; } = apiHash;

    public byte[]? Session { get; } = session;

    public TelegramConnectionPurpose Purpose { get; } = purpose;

    public NotificationReadMode ReadMode { get; } = readMode;
}
